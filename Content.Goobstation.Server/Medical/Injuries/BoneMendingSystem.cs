using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared.Bed.Components;
using Content.Shared.Body.Part;
using Content.Shared.Buckle.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class BoneMendingSystem : EntitySystem
{
    [Dependency] private HandTreatmentSystem _hand = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(5);
    private const float CrackedPerSecond = 0.08f;
    private const float DamagedPerSecond = 0.16f;
    private const float HairlineIntegrity = 40f;
    private const float HairlineSeconds = 125f;
    private const float CastMultiplier = 2f;
    private const float BedMultiplier = 2f;

    private readonly List<(Entity<BoneComponent> Bone, Entity<BodyPartComponent> Part, EntityUid Body)> _mending = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _mending.Clear();
        var query = EntityQueryEnumerator<BoneComponent>();
        while (query.MoveNext(out var uid, out var bone))
        {
            if (!bone.Splinted
                || bone.BoneSeverity == BoneSeverity.Broken
                || bone.BoneWoundable is not { } woundable
                || !TryComp<BodyPartComponent>(woundable, out var part)
                || part.Body is not { } body
                || _mobState.IsDead(body)
                || IsRunning(body))
                continue;

            _mending.Add(((uid, bone), (woundable, part), body));
        }

        foreach (var (bone, part, body) in _mending)
        {
            _trauma.ApplyDamageToBone(bone, -GetMendAmount(bone.Comp, IsInBed(body)), bone.Comp);

            if (!bone.Comp.Splinted)
                _popup.PopupEntity(Loc.GetString("bone-mended", ("part", _hand.PartName(part.Comp))), body, body);
        }
    }

    private bool IsRunning(EntityUid body)
    {
        return TryComp<InputMoverComponent>(body, out var mover)
            && mover.HasDirectionalMovement
            && mover.Sprinting
            && !_standing.IsDown(body);
    }

    private bool IsInBed(EntityUid body)
    {
        return TryComp<BuckleComponent>(body, out var buckle) && HasComp<HealOnBuckleComponent>(buckle.BuckledTo);
    }

    private static float GetMendAmount(BoneComponent bone, bool inBed)
    {
        var rate = bone.BoneSeverity switch
        {
            BoneSeverity.Cracked => CrackedPerSecond,
            BoneSeverity.Damaged => DamagedPerSecond,
            _ => MathF.Max(DamagedPerSecond, (bone.IntegrityCap.Float() - HairlineIntegrity) / HairlineSeconds),
        };

        return rate * (bone.Cast ? CastMultiplier : 1f) * (inBed ? BedMultiplier : 1f) * (float) UpdateInterval.TotalSeconds;
    }
}
