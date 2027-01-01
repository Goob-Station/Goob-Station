using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Body.Part;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class CollapsedLungSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private InjurySystem _injury = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    private static readonly ProtoId<TraumaTypePrototype> CollapsedLung = "CollapsedLung";
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private const float BrokenRibChance = 0.35f;
    private const float MinOxygenLimit = 0.4f;
    private const float FailingSeverity = 0.95f;
    private const int BreathCycle = 3;
    private const float DirtyStep = 0.02f;

    private readonly Dictionary<EntityUid, float> _severities = new();
    private readonly List<EntityUid> _recovered = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _severities.Clear();
        var lungs = EntityQueryEnumerator<CollapsedLungComponent, TraumaComponent>();
        while (lungs.MoveNext(out var uid, out var lung, out var trauma))
        {
            if (!_injury.TryGetPart(trauma, out _, out var body))
                continue;

            var stabilized = HasComp<StabilizedTraumaComponent>(uid);
            if (!stabilized && !_mobState.IsDead(body))
                lung.Severity = MathF.Min(1f, lung.Severity + lung.GrowthPerSecond * (float) UpdateInterval.TotalSeconds);

            var severity = stabilized ? MathF.Min(lung.Severity, lung.StabilizedSeverity) : lung.Severity;
            _severities[body] = MathF.Max(severity, _severities.GetValueOrDefault(body));
        }

        _recovered.Clear();
        var breathers = EntityQueryEnumerator<LabouredBreathingComponent>();
        while (breathers.MoveNext(out var uid, out _))
        {
            if (!_severities.ContainsKey(uid))
                _recovered.Add(uid);
        }

        foreach (var uid in _recovered)
        {
            RemComp<LabouredBreathingComponent>(uid);
        }

        foreach (var (uid, severity) in _severities)
        {
            var breathing = EnsureComp<LabouredBreathingComponent>(uid);
            if (Math.Abs(breathing.Severity - severity) < DirtyStep)
                continue;

            breathing.Severity = severity;
            Dirty(uid, breathing);
        }
    }

    [SubscribeLocalEvent]
    private void OnInduced(Entity<CollapsedLungComponent> ent, ref TraumaInducedEvent args)
    {
        if (_injury.TryGetPart(args.Trauma.Comp, out _, out var body))
            _popup.PopupEntity(Loc.GetString("collapsed-lung-induced"), body, body, PopupType.LargeCaution);
    }

    [SubscribeLocalEvent]
    private void OnBoneBroken(ref BoneSeverityChangedEvent args)
    {
        if (args.NewSeverity != BoneSeverity.Broken
            || args.OldSeverity == BoneSeverity.Broken
            || args.Bone.Comp.BoneWoundable is not { } partUid
            || !TryComp<BodyPartComponent>(partUid, out var part)
            || part.PartType != BodyPartType.Chest
            || !TryComp<WoundableComponent>(partUid, out var woundable)
            || !_random.Prob(BrokenRibChance))
            return;

        _trauma.TryInflictTrauma((partUid, woundable), CollapsedLung, 12);
    }

    [SubscribeLocalEvent]
    private void OnOxygenLimit(Entity<LabouredBreathingComponent> ent, ref GetBrainOxygenLimitEvent args)
    {
        args.Limit = MathF.Min(args.Limit, MathHelper.Lerp(1f, MinOxygenLimit, ent.Comp.Severity));
    }

    [SubscribeLocalEvent]
    private void OnBreathAttempt(Entity<LabouredBreathingComponent> ent, ref BreathAttemptEvent args)
    {
        if (ent.Comp.Severity < FailingSeverity)
            return;

        ent.Comp.Breaths = (ent.Comp.Breaths + 1) % BreathCycle;
        if (ent.Comp.Breaths != 0)
            args.Cancelled = true;
    }
}
