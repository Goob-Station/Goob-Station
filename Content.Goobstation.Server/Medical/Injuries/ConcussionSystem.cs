using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared.Bed.Sleep;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Medical;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class ConcussionSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private BlurryVisionSystem _blur = default!;
    [Dependency] private InjurySystem _injury = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private TraumaSystem _trauma = default!;
    [Dependency] private VomitSystem _vomit = default!;

    private static readonly ProtoId<TraumaTypePrototype> Concussion = "Concussion";
    private static readonly EntProtoId Unconscious = "StatusEffectForcedSleeping";
    private static readonly EntProtoId Slurred = "StatusEffectSlurred";

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan KnockoutTime = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan SlurTime = TimeSpan.FromSeconds(3);

    private const float DecayPerSecond = 1f / 240f;
    private const float SleepMultiplier = 4f;
    private const float SlurLevel = 1f;
    private const float VomitChance = 0.01f;
    private const float DirtyStep = 0.05f;

    private readonly List<Entity<ConcussedComponent>> _concussed = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _concussed.Clear();
        var query = EntityQueryEnumerator<ConcussedComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            _concussed.Add((uid, comp));
        }

        foreach (var ent in _concussed)
        {
            UpdateConcussion(ent);
        }
    }

    private void UpdateConcussion(Entity<ConcussedComponent> ent)
    {
        if (_mobState.IsDead(ent))
            return;

        var decay = HasComp<SleepingComponent>(ent) ? DecayPerSecond * SleepMultiplier : DecayPerSecond;
        AdjustLevel(ent, -decay);

        if (!_mobState.IsAlive(ent) || ent.Comp.ExactLevel <= 0f)
            return;

        if (ent.Comp.ExactLevel > SlurLevel)
            _status.TryUpdateStatusEffectDuration(ent, Slurred, SlurTime);

        if (ent.Comp.ExactLevel >= ConcussionEffectsSystem.SevereLevel && _random.Prob(VomitChance))
            _vomit.Vomit(ent);
    }

    [SubscribeLocalEvent]
    private void OnInduced(Entity<ConcussionTraumaComponent> ent, ref TraumaInducedEvent args)
    {
        if (_injury.TryGetPart(args.Trauma.Comp, out _, out var body))
            Concuss(body);
    }

    [SubscribeLocalEvent]
    private void OnReinflicted(Entity<ConcussionTraumaComponent> ent, ref TraumaReinflictedEvent args)
    {
        if (_injury.TryGetPart(args.Trauma.Comp, out _, out var body))
            Concuss(body);
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<ConcussedComponent> ent, ref RejuvenateEvent args)
    {
        AdjustLevel(ent, -ConcussedComponent.MaxLevel);
    }

    private void Concuss(EntityUid body)
    {
        var comp = EnsureComp<ConcussedComponent>(body);
        AdjustLevel((body, comp), 1f);
        _popup.PopupEntity(Loc.GetString("concussion-induced"), body, body, PopupType.LargeCaution);

        if (comp.ExactLevel >= ConcussedComponent.MaxLevel)
            _status.TryUpdateStatusEffectDuration(body, Unconscious, KnockoutTime);
    }

    public void AdjustLevel(Entity<ConcussedComponent> ent, float amount)
    {
        ent.Comp.ExactLevel = Math.Clamp(ent.Comp.ExactLevel + amount, 0f, ConcussedComponent.MaxLevel);
        if (ent.Comp.ExactLevel <= 0f)
        {
            Clear(ent);
            return;
        }

        var old = ent.Comp.Level;
        if (Math.Abs(old - ent.Comp.ExactLevel) < DirtyStep)
            return;

        ent.Comp.Level = ent.Comp.ExactLevel;
        Dirty(ent);

        if (MathF.Ceiling(old) == MathF.Ceiling(ent.Comp.Level))
            return;

        _blur.UpdateBlurMagnitude(ent.Owner);
        _speed.RefreshMovementSpeedModifiers(ent);
    }

    private void Clear(EntityUid uid)
    {
        RemComp<ConcussedComponent>(uid);
        _blur.UpdateBlurMagnitude(uid);
        _speed.RefreshMovementSpeedModifiers(uid);

        if (!_trauma.TryGetBodyTraumas(uid, out var traumas, Concussion))
            return;

        foreach (var trauma in traumas)
        {
            _trauma.RemoveTrauma(trauma);
        }
    }
}
