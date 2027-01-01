using System.Linq;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class FractureStrainSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InjurySystem _injury = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(3);
    private const float StrainDamage = 1.5f;
    private const float StrainPain = 5f;

    private readonly List<EntityUid> _runners = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _runners.Clear();
        var query = EntityQueryEnumerator<BodyComponent, InputMoverComponent>();
        while (query.MoveNext(out var uid, out var body, out var mover))
        {
            if (body.LegEntities.Count > 0 && mover.HasDirectionalMovement && mover.Sprinting)
                _runners.Add(uid);
        }

        foreach (var uid in _runners)
        {
            if (!_standing.IsDown(uid) && _mobState.IsAlive(uid))
                StrainLegs(uid);
        }
    }

    private void StrainLegs(EntityUid uid)
    {
        foreach (var (partUid, part) in _body.GetBodyChildren(uid).ToList())
        {
            if (part.PartType is not (BodyPartType.Leg or BodyPartType.Foot)
                || !TryComp<WoundableComponent>(partUid, out var woundable)
                || woundable.Bone.ContainedEntities.Count == 0
                || !TryComp<BoneComponent>(woundable.Bone.ContainedEntities[0], out var bone)
                || bone.Splinted
                || bone.BoneSeverity < BoneSeverity.Cracked)
                continue;

            _trauma.ApplyDamageToBone(woundable.Bone.ContainedEntities[0], StrainDamage, bone);
            _injury.CausePain(uid, partUid, StrainPain);
            _popup.PopupEntity(Loc.GetString("fracture-strain"), uid, uid, PopupType.SmallCaution);
            return;
        }
    }
}
