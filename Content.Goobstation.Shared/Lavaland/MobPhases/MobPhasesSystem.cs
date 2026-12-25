using System.Diagnostics.CodeAnalysis;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.ActionBlocker;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using JetBrains.Annotations;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Lavaland.MobPhases;

public sealed partial class MobPhasesSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;

    public override void Initialize()
    {
        base.Initialize();

        // This to run before MobThresholdSystem so I didn't use [SubscribeLocalEvent], lemme know if there is a way to use them together
        SubscribeLocalEvent<MobPhasesComponent, DamageChangedEvent>(OnDamage, before: new[] { typeof(MobThresholdSystem) });
    }

    [SubscribeLocalEvent]
    private void OnInit(Entity<MobPhasesComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.PhaseThresholds = new Dictionary<FixedPoint2, int>(ent.Comp.BasePhaseThresholds);
        ent.Comp.StartPhase = ent.Comp.CurrentPhase;
        SaveStartThresholds(ent);
        Dirty(ent);

        ApplyThresholds(ent);
        ApplyModifiers(ent);
    }

    /// <summary>
    /// Puts the mob back in the phase it started in, with the thresholds and modifiers that phase has.
    /// Heal the mob first.
    /// </summary>
    [PublicAPI]
    public void ResetPhase(Entity<MobPhasesComponent?> ent)
    {
        if (!Resolve(ent.Owner, ref ent.Comp, false)) return;

        var phases = ent.Comp;
        var oldPhase = phases.CurrentPhase;

        if (phases.Transitioning)
        {
            EndTransition((ent.Owner, phases));
        }

        foreach (var (state, damage) in phases.StartThresholds)
        {
            _thresholds.SetMobStateThreshold(ent.Owner, damage, state);
        }

        phases.CurrentPhase = phases.StartPhase;
        phases.PhaseThresholds = new Dictionary<FixedPoint2, int>(phases.BasePhaseThresholds);
        Dirty(ent.Owner, phases);

        ApplyThresholds((ent.Owner, phases));
        ApplyModifiers((ent.Owner, phases));

        if (oldPhase != phases.CurrentPhase)
        {
            RaiseLocalEvent(ent.Owner, new MobPhaseChangedEvent(oldPhase, phases.CurrentPhase));
        }
    }

    private void SaveStartThresholds(Entity<MobPhasesComponent> ent)
    {
        foreach (var data in ent.Comp.Phases.Values)
        {
            foreach (var state in data.Thresholds.Keys)
            {
                if (_thresholds.TryGetThresholdForState(ent, state, out var threshold))
                {
                    ent.Comp.StartThresholds[state] = threshold.Value;
                }
            }
        }
    }

    private void OnDamage(Entity<MobPhasesComponent> ent, ref DamageChangedEvent args)
    {
        if (TryDefeatPhase(ent, args.Damageable)) return;

        if (ent.Comp.Transitioning) return;

        UpdatePhases(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnBeforeDamage(Entity<MobPhasesComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (!args.CanBeCancelled || !IsInvulnerable(ent.Comp) || !args.Damage.AnyPositive()) return;

        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnUpdateCanMove(Entity<MobPhasesComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (!IsFrozen(ent.Comp)) return;

        args.Cancel();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MobPhasesComponent>();
        while (query.MoveNext(out var uid, out var phases))
        {
            if (!phases.Transitioning) continue;

            if (_timing.CurTime >= phases.TransitionEnd)
            {
                EndTransition((uid, phases));
                continue;
            }

            HealTransition((uid, phases));
        }
    }

    /// <summary>
    /// Updates current phase according to damage thresholds.
    /// </summary>
    [PublicAPI]
    public void UpdatePhases(Entity<MobPhasesComponent?, DamageableComponent?> ent)
    {
        if (!Resolve(ent.Owner, ref ent.Comp1, ref ent.Comp2, false)) return;

        var phases = ent.Comp1;
        var damageable = ent.Comp2;
        var newPhase = phases.CurrentPhase;

        var thresholds = new List<KeyValuePair<FixedPoint2, int>>(phases.PhaseThresholds);
        thresholds.Sort((a, b) => b.Key.CompareTo(a.Key));

        foreach (var (threshold, phase) in thresholds)
        {
            if (damageable.TotalDamage < threshold) continue;

            if (phase < phases.CurrentPhase && !phases.CanSwitchBack) continue;

            newPhase = phase;
            break;
        }

        if (newPhase == phases.CurrentPhase) return;

        EnterPhase((ent.Owner, phases), newPhase);
    }

    [PublicAPI]
    public bool IsTransitioning(Entity<MobPhasesComponent?> ent)
    {
        return Resolve(ent.Owner, ref ent.Comp, false) && ent.Comp.Transitioning;
    }

    private bool TryDefeatPhase(Entity<MobPhasesComponent> ent, DamageableComponent damageable)
    {
        if (!ent.Comp.Phases.TryGetValue(ent.Comp.CurrentPhase, out var data) || data.NextPhase is not { } next) return false;

        if (!_thresholds.TryGetDeadThreshold(ent, out var dead) || damageable.TotalDamage < dead.Value) return false;

        if (!ent.Comp.Phases.ContainsKey(next))
        {
            Log.Error($"{ToPrettyString(ent)} can't leave phase {ent.Comp.CurrentPhase}, phase {next} isn't defined.");
            return false;
        }

        RaiseLocalEvent(ent.Owner, new MobPhaseDefeatedEvent(ent.Comp.CurrentPhase));
        EnterPhase(ent, next);

        if (_thresholds.TryGetDeadThreshold(ent, out var newDead) && damageable.TotalDamage >= newDead.Value)
        {
            Log.Error($"{ToPrettyString(ent)} is still at or above its Dead threshold after entering phase {next} and will die. Raise the phase's Dead threshold or restore its health instantly.");
        }

        return true;
    }

    private void EnterPhase(Entity<MobPhasesComponent> ent, int phase)
    {
        var oldPhase = ent.Comp.CurrentPhase;
        ent.Comp.CurrentPhase = phase;
        Dirty(ent);

        ClampDamage(ent);
        ApplyThresholds(ent);
        ApplyModifiers(ent);
        RaiseLocalEvent(ent.Owner, new MobPhaseChangedEvent(oldPhase, phase));
        StartTransition(ent);
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<MobPhasesComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        ApplyModifiers(ent);
    }

    private void ApplyModifiers(Entity<MobPhasesComponent> ent)
    {
        if (!ent.Comp.Phases.TryGetValue(ent.Comp.CurrentPhase, out var data)) return;

        foreach (var modifier in data.Modifiers)
        {
            modifier.Apply(ent.Owner, EntityManager);
        }
    }

    private void ApplyThresholds(Entity<MobPhasesComponent> ent)
    {
        if (!ent.Comp.Phases.TryGetValue(ent.Comp.CurrentPhase, out var data)) return;

        if (data.Thresholds.TryGetValue(MobState.Dead, out var dead))
        {
            _thresholds.SetMobStateThreshold(ent, dead, MobState.Dead);
        }

        foreach (var (state, damage) in data.Thresholds)
        {
            if (state == MobState.Dead) continue;

            _thresholds.SetMobStateThreshold(ent, damage, state);
        }
    }

    /// <summary>
    /// This is kinda LARP because it's a major skill issue if you accidentally configuered the megafauna wrong, but this basically makes it so that if you fucked up when
    /// setting the health threshold of a phase the boss doesn't just instantly explode into dust.
    /// </summary>
    private void ClampDamage(Entity<MobPhasesComponent> ent)
    {
        if (!ent.Comp.Phases.TryGetValue(ent.Comp.CurrentPhase, out var data) || !data.Thresholds.TryGetValue(MobState.Dead, out var dead) || !TryComp(ent, out DamageableComponent? damageable)) return;

        var total = damageable.TotalDamage.Float();
        var excess = total - (dead.Float() - 1f);

        if (excess <= 0f) return;

        var heal = damageable.Damage * -(excess / total);
        _damageable.ChangeDamage((ent.Owner, damageable), heal, ignoreResistances: true, interruptsDoAfters: false, canBeCancelled: false, targetPart: TargetBodyPart.All);
    }

    private bool TryGetTransition(MobPhasesComponent comp, [NotNullWhen(true)] out MobPhaseTransition? transition)
    {
        transition = null;

        if (!comp.Phases.TryGetValue(comp.CurrentPhase, out var data)) return false;

        transition = data.Transition;
        return transition is not null;
    }

    private bool IsInvulnerable(MobPhasesComponent comp)
    {
        return comp.Transitioning && TryGetTransition(comp, out var transition) && transition.Invulnerable;
    }

    private bool IsFrozen(MobPhasesComponent comp)
    {
        return comp.Transitioning && TryGetTransition(comp, out var transition) && transition.Freeze;
    }

    private void StartTransition(Entity<MobPhasesComponent> ent)
    {
        if (!TryGetTransition(ent.Comp, out var transition)) return;

        if (transition.Duration <= 0f)
        {
            RestoreHealth(ent, transition, 1f);
            return;
        }

        ent.Comp.Transitioning = true;
        ent.Comp.TransitionStart = _timing.CurTime;
        ent.Comp.TransitionEnd = _timing.CurTime + TimeSpan.FromSeconds(transition.Duration);
        Dirty(ent);

        _blocker.UpdateCanMove(ent);
        RaiseLocalEvent(ent.Owner, new MobPhaseTransitionStartedEvent(ent.Comp.CurrentPhase));
    }

    private void EndTransition(Entity<MobPhasesComponent> ent)
    {
        ent.Comp.Transitioning = false;
        Dirty(ent);

        _blocker.UpdateCanMove(ent);
        RaiseLocalEvent(ent.Owner, new MobPhaseTransitionEndedEvent(ent.Comp.CurrentPhase));
    }

    private void HealTransition(Entity<MobPhasesComponent> ent)
    {
        if (!TryGetTransition(ent.Comp, out var transition)) return;

        var remaining = (float) (ent.Comp.TransitionEnd - _timing.CurTime).TotalSeconds;
        var tick = (float) _timing.TickPeriod.TotalSeconds;

        RestoreHealth(ent, transition, remaining <= tick ? 1f : tick / remaining);
    }

    /// <summary>
    /// Heals the damage when switching phases.
    /// </summary>
    private void RestoreHealth(EntityUid uid, MobPhaseTransition transition, float fraction)
    {
        if (transition.RestoreHealthTo is not { } restore || !TryComp(uid, out DamageableComponent? damageable) || !_thresholds.TryGetDeadThreshold(uid, out var dead)) return;

        var total = damageable.TotalDamage.Float();
        var deficit = total - dead.Value.Float() * (1f - restore);

        if (deficit <= 0f) return;

        var heal = damageable.Damage * -(deficit * fraction / total);
        _damageable.ChangeDamage((uid, damageable), heal, ignoreResistances: true, interruptsDoAfters: false, canBeCancelled: false, targetPart: TargetBodyPart.All);
    }

    /// <summary>
    /// Scales all phases by modifier.
    /// </summary>
    [PublicAPI]
    public void ScaleAllPhaseThresholds(Entity<MobPhasesComponent?> ent, float scale)
    {
        if (!Resolve(ent.Owner, ref ent.Comp, false)) return;

        var thresholds = new Dictionary<FixedPoint2, int>(ent.Comp.PhaseThresholds);
        foreach (var (damageThreshold, state) in thresholds)
        {
            ent.Comp.PhaseThresholds.Remove(damageThreshold);
            ent.Comp.PhaseThresholds.Add(damageThreshold * scale, state);
        }

        Dirty(ent.Owner, ent.Comp);
    }

    /// <summary>
    /// Sets phase thresholds back to default that got set on MapInit.
    /// </summary>
    [PublicAPI]
    public void UnscaleAllPhaseThresholds(Entity<MobPhasesComponent?> ent)
    {
        if (!Resolve(ent.Owner, ref ent.Comp, false)) return;

        ent.Comp.PhaseThresholds = new Dictionary<FixedPoint2, int>(ent.Comp.BasePhaseThresholds);
        Dirty(ent.Owner, ent.Comp);
    }

    [PublicAPI]
    public void SetPhaseThreshold(Entity<MobPhasesComponent?> ent, FixedPoint2 damage, int phase)
    {
        if (!Resolve(ent.Owner, ref ent.Comp, false)) return;

        var thresholds = new Dictionary<FixedPoint2, int>(ent.Comp.PhaseThresholds);
        foreach (var (damageThreshold, state) in thresholds)
        {
            if (state != phase) continue;

            ent.Comp.PhaseThresholds.Remove(damageThreshold);
        }

        ent.Comp.PhaseThresholds[damage] = phase;
        Dirty(ent.Owner, ent.Comp);
    }

    /// <summary>
    /// Gets the Dead threshold the current phase defines, if it defines one.
    /// </summary>
    [PublicAPI]
    public bool TryGetPhaseDeadThreshold(Entity<MobPhasesComponent?> ent, [NotNullWhen(true)] out FixedPoint2? threshold)
    {
        threshold = null;

        if (!Resolve(ent.Owner, ref ent.Comp, false) || !ent.Comp.Phases.TryGetValue(ent.Comp.CurrentPhase, out var data) || !data.Thresholds.TryGetValue(MobState.Dead, out var dead)) return false;

        threshold = dead;
        return true;
    }
}
