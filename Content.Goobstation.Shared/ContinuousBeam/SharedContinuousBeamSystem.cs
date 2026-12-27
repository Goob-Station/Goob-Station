using System.Numerics;
using Content.Shared._Goobstation.Weapons.Ranged;
using Content.Shared.Damage.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.ContinuousBeam;

public readonly record struct BeamTrace(MapCoordinates Start, Vector2 Direction, float Length, EntityUid? Blocker);

public abstract partial class SharedContinuousBeamSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected SharedAudioSystem Audio = default!;
    [Dependency] protected SharedTransformSystem Transforms = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    private EntityQuery<MobStateComponent> _mobQuery;
    private EntityQuery<RequireProjectileTargetComponent> _requireTargetQuery;

    public override void Initialize()
    {
        base.Initialize();

        _mobQuery = GetEntityQuery<MobStateComponent>();
        _requireTargetQuery = GetEntityQuery<RequireProjectileTargetComponent>();

        SubscribeLocalEvent<ContinuousBeamGunComponent, GunShootOverrideEvent>(OnGunShootOverride);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = Timing.CurTime;
        var query = EntityQueryEnumerator<ContinuousBeamComponent>();
        while (query.MoveNext(out var uid, out var beam))
        {
            if (beam.Active && beam.ActiveUntil is { } until && curTime > until)
                SetActive((uid, beam), false);
        }
    }

    public void SetActive(Entity<ContinuousBeamComponent?> ent, bool active)
    {
        if (!Resolve(ent, ref ent.Comp, false) || ent.Comp.Active == active)
            return;

        ent.Comp.Active = active;
        ent.Comp.NextTick = Timing.CurTime;

        if (active)
        {
            Audio.PlayPredicted(ent.Comp.StartSound, ent.Owner, ent.Comp.Shooter);
        }
        else
        {
            ent.Comp.Shooter = null;
            ent.Comp.AimDirection = null;
            ent.Comp.Target = null;
            ent.Comp.ActiveUntil = null;
            ent.Comp.Length = 0f;
            ent.Comp.Obstructed = false;
            ent.Comp.Blocker = null;
            ent.Comp.Victims.Clear();
        }

        Dirty(ent);
    }

    public void SetLocalDirection(Entity<ContinuousBeamComponent?> ent, Vector2 direction)
    {
        if (!Resolve(ent, ref ent.Comp, false) || ent.Comp.LocalDirection == direction)
            return;

        ent.Comp.LocalDirection = direction;
        Dirty(ent);
    }

    public bool TryTrace(Entity<ContinuousBeamComponent> ent, List<EntityUid>? penetrated, out BeamTrace trace, Vector2? directionOverride = null)
    {
        trace = default;
        var beam = ent.Comp;

        var (worldPos, worldRot) = Transforms.GetWorldPositionRotation(ent.Owner);
        var mapId = Transform(ent.Owner).MapID;
        if (mapId == MapId.Nullspace)
            return false;

        var direction = directionOverride ?? beam.AimDirection ?? worldRot.RotateVec(beam.LocalDirection);
        if (direction.LengthSquared() <= 0.0001f)
            return false;

        direction = Vector2.Normalize(direction);
        var start = new MapCoordinates(worldPos + direction * beam.Offset, mapId);

        var ray = new CollisionRay(start.Position, direction, (int) beam.CollisionMask);
        var hits = new List<RayCastResults>(_physics.IntersectRayWithPredicate(mapId,
            ray,
            (ent.Owner, beam.Shooter),
            static (uid, state) => uid == state.Owner || uid == state.Shooter,
            beam.Range,
            false));
        hits.Sort((a, b) => a.Distance.CompareTo(b.Distance));

        var length = beam.Range;
        EntityUid? blocker = null;

        foreach (var hit in hits)
        {
            var hitEnt = hit.HitEntity;
            if (hitEnt != beam.Target
                && _requireTargetQuery.TryComp(hitEnt, out var requireTarget)
                && requireTarget.Active)
                continue;

            if (beam.PenetrateMobs && _mobQuery.HasComp(hitEnt))
            {
                if (penetrated != null && !penetrated.Contains(hitEnt))
                    penetrated.Add(hitEnt);
                continue;
            }

            blocker = hitEnt;
            length = hit.Distance;
            break;
        }

        trace = new BeamTrace(start, direction, length, blocker);
        return true;
    }

    private void OnGunShootOverride(Entity<ContinuousBeamGunComponent> ent, ref GunShootOverrideEvent args)
    {
        if (!TryComp<ContinuousBeamComponent>(ent, out var beam))
            return;

        args.Handled = true;

        foreach (var (ammo, _) in args.Ammo)
        {
            if (ammo is { } ammoEnt && !_container.IsEntityInContainer(ammoEnt))
                PredictedDel(ammoEnt);
        }

        var from = Transforms.ToMapCoordinates(args.FromCoordinates);
        var to = Transforms.ToMapCoordinates(args.ToCoordinates);
        var direction = to.Position - from.Position;
        if (from.MapId != to.MapId || direction.LengthSquared() <= 0.0001f)
            return;

        beam.AimDirection = Vector2.Normalize(direction);
        beam.Target = CompOrNull<GunComponent>(ent)?.Target;
        beam.ActiveUntil = Timing.CurTime + ent.Comp.KeepAlive;

        if (!beam.Active || beam.Shooter != args.User)
        {
            beam.Shooter = args.User;
            beam.Active = false;
            SetActive((ent, beam), true);
            return;
        }

        Dirty(ent, beam);
    }
}
