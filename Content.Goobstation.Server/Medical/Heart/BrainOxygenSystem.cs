using Content.Goobstation.Shared.Medical.Heart;
using Content.Server.Speech.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.HealthExaminable;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Rejuvenate;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Heart;

public sealed partial class BrainOxygenSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private static readonly ProtoId<DamageTypePrototype> Asphyxiation = "Asphyxiation";
    private static readonly EntProtoId Unconscious = "StatusEffectForcedSleeping";
    private static readonly EntProtoId Drowsiness = "StatusEffectDrowsiness";

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan SymptomTime = TimeSpan.FromSeconds(3);

    private const float ArrestDrain = 0.25f;
    private const float Drain = 0.08f;
    private const float Recovery = 0.06f;
    private const float SustainedLevel = 0.45f;
    private const float ArrestUnconsciousLevel = 0.5f;
    private const float UnconsciousLevel = 0.02f;
    private const float DrowsyLevel = 0.3f;
    private const float SlowSpeechLevel = 0.5f;
    private const float BlueLipsLevel = 0.6f;
    private const float RevivedLevel = 0.3f;
    private const float WoozyBloodLevel = 0.7f;
    private const float MinBloodLimit = 0.35f;
    private const float DirtyStep = 0.02f;

    private readonly List<Entity<BrainOxygenComponent, MobStateComponent>> _brains = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _brains.Clear();
        var query = EntityQueryEnumerator<BrainOxygenComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var brain, out var mobState))
        {
            _brains.Add((uid, brain, mobState));
        }

        foreach (var ent in _brains)
        {
            UpdateBrain((ent.Owner, ent.Comp1), ent.Comp2);
        }
    }

    private void UpdateBrain(Entity<BrainOxygenComponent> ent, MobStateComponent mobState)
    {
        if (_mobState.IsDead(ent, mobState))
        {
            SetLevel(ent, RevivedLevel);
            SetSlowed(ent, false);
            return;
        }

        var supported = HasComp<LifeSupportedComponent>(ent);
        var arrested = TryComp<CardiacArrestComponent>(ent, out var arrest) && !supported;
        var sustained = arrested && _timing.CurTime < arrest!.SustainedUntil;

        var target = supported ? 1f : GetSupply(ent);
        if (arrested)
            target = sustained ? MathF.Min(target, SustainedLevel) : 0f;

        var drain = arrested && !sustained ? ArrestDrain : Drain;
        var step = Math.Clamp(target - ent.Comp.ExactLevel, -drain, Recovery);
        SetLevel(ent, ent.Comp.ExactLevel + step * (float) UpdateInterval.TotalSeconds);

        var level = ent.Comp.ExactLevel;
        SetSlowed(ent, level < SlowSpeechLevel);

        if (_mobState.IsCritical(ent, mobState))
            return;

        if (level < DrowsyLevel)
            _status.TryUpdateStatusEffectDuration(ent, Drowsiness, SymptomTime);

        if (level <= UnconsciousLevel || arrested && level <= ArrestUnconsciousLevel)
            _status.TryUpdateStatusEffectDuration(ent, Unconscious, SymptomTime);
    }

    private float GetSupply(EntityUid uid)
    {
        var supply = 1f;
        if (_threshold.TryGetThresholdForState(uid, MobState.Critical, out var crit) && crit.Value > 0)
            supply = 1f - GetVitalAsphyxiation(uid) / crit.Value.Float();

        var ev = new GetBrainOxygenLimitEvent(1f);
        RaiseLocalEvent(uid, ref ev);
        supply = MathF.Min(supply, ev.Limit);

        if (HasComp<BloodstreamComponent>(uid))
        {
            var blood = Math.Clamp(_bloodstream.GetBloodLevel(uid) / WoozyBloodLevel, 0f, 1f);
            supply = MathF.Min(supply, MathHelper.Lerp(MinBloodLimit, 1f, blood));
        }

        return Math.Clamp(supply, 0f, 1f);
    }

    private float GetVitalAsphyxiation(EntityUid uid)
    {
        var total = 0f;
        var hasParts = false;
        foreach (var (partUid, part) in _body.GetBodyChildren(uid))
        {
            if (part.PartType is not (BodyPartType.Head or BodyPartType.Chest or BodyPartType.Groin)
                || !TryComp<DamageableComponent>(partUid, out var damageable))
                continue;

            hasParts = true;
            total += GetAsphyxiation(damageable);
        }

        return !hasParts && TryComp<DamageableComponent>(uid, out var body) ? GetAsphyxiation(body) : total;
    }

    private static float GetAsphyxiation(DamageableComponent damageable)
    {
        return damageable.Damage.DamageDict.TryGetValue(Asphyxiation, out var amount) ? amount.Float() : 0f;
    }

    private void SetLevel(Entity<BrainOxygenComponent> ent, float level)
    {
        ent.Comp.ExactLevel = Math.Clamp(level, 0f, 1f);
        var rounded = MathF.Round(ent.Comp.ExactLevel / DirtyStep) * DirtyStep;
        if (MathHelper.CloseTo(rounded, ent.Comp.Level, DirtyStep / 2f))
            return;

        ent.Comp.Level = rounded;
        Dirty(ent);
    }

    private void SetSlowed(Entity<BrainOxygenComponent> ent, bool slowed)
    {
        if (ent.Comp.Slowed == slowed)
            return;

        if (!slowed)
            RemComp<SlowAccentComponent>(ent);
        else if (HasComp<SlowAccentComponent>(ent))
            return;
        else
            AddComp<SlowAccentComponent>(ent);

        ent.Comp.Slowed = slowed;
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<BrainOxygenComponent> ent, ref RejuvenateEvent args)
    {
        SetLevel(ent, 1f);
        SetSlowed(ent, false);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<BrainOxygenComponent> ent, ref HealthBeingExaminedEvent args)
    {
        if (ent.Comp.Level >= BlueLipsLevel || _mobState.IsDead(ent))
            return;

        args.Message.PushNewline();
        args.Message.AddMarkupOrThrow(Loc.GetString("brain-oxygen-blue-lips", ("target", Identity.Entity(ent, EntityManager))));
    }
}
