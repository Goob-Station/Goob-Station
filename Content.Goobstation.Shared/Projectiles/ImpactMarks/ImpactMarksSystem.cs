using System.Numerics;
using Content.Shared._Trauma.Projectiles;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Projectiles.ImpactMarks;

public sealed partial class ImpactMarksSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly ProtoId<DamageGroupPrototype> BruteGroup = "Brute";
    private static readonly ProtoId<DamageGroupPrototype> BurnGroup = "Burn";

    private const float PixelSize = 1f / 32f;

    private EntityQuery<BulletHolesComponent> _holesQuery;
    private EntityQuery<ImpactDebrisComponent> _debrisQuery;
    private EntityQuery<MeleeWeaponComponent> _meleeQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;
    private EntityQuery<PredictedShooterComponent> _shooterQuery;

    public override void Initialize()
    {
        base.Initialize();

        _holesQuery = GetEntityQuery<BulletHolesComponent>();
        _debrisQuery = GetEntityQuery<ImpactDebrisComponent>();
        _meleeQuery = GetEntityQuery<MeleeWeaponComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();
        _shooterQuery = GetEntityQuery<PredictedShooterComponent>();
    }

    [SubscribeLocalEvent]
    private void OnProjectileHit(Entity<ProjectileComponent> ent, ref ProjectileHitEvent args)
    {
        if (!_holesQuery.HasComp(args.Target) && !_debrisQuery.HasComp(args.Target))
            return;

        if (!_physicsQuery.TryComp(ent, out var physics) || physics.LinearVelocity.LengthSquared() < 0.0001f)
            return;

        var position = _transform.GetMapCoordinates(ent);
        TryMark(args.Target, position, physics.LinearVelocity, args.Damage, ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnHitscanHit(Entity<HitscanBasicRaycastComponent> ent, ref HitscanRaycastFiredEvent args)
    {
        if (args.Data.HitEntity is not { } target || args.Data.HitCoordinates is not { } position)
            return;

        if (!_holesQuery.HasComp(target) && !_debrisQuery.HasComp(target))
            return;

        if (!TryComp<HitscanBasicDamageComponent>(ent, out var damage))
            return;

        TryMark(target, position, args.Data.ShotDirection, damage.Damage, ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnAttacked(Entity<BulletHolesComponent> ent, ref AttackedEvent args)
    {
        if (!_net.IsServer || !_meleeQuery.TryComp(args.Used, out var melee))
            return;

        var brute = GetGroupDamage(_melee.GetDamage(args.Used, args.User, melee), BruteGroup);
        if (brute < ent.Comp.DentMinDamage)
            return;

        var (wallPos, wallRot) = _transform.GetWorldPositionRotation(ent);
        var toWall = wallPos - _transform.GetWorldPosition(args.User);
        if (toWall.LengthSquared() < 0.0001f)
            return;

        var localDir = (-wallRot).RotateVec(toWall.Normalized());
        var entry = GetEntryPoint(-localDir, localDir);
        var lateral = new Vector2(-localDir.Y, localDir.X) * _random.NextFloat(-0.5f, 0.5f);
        var offset = entry + lateral + localDir * _random.NextFloat(0f, ent.Comp.MaxDepth);

        AddHole(ent, offset, ent.Comp.DentMaxOffset, BulletHoleType.Dent, (byte) _random.Next(ent.Comp.DentVariants));
    }

    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<BulletHolesComponent> ent, ref DamageChangedEvent args)
    {
        if (!_net.IsServer || args.Damageable.TotalDamage > 0 || ent.Comp.Holes.Count == 0)
            return;

        ent.Comp.Holes.Clear();
        ent.Comp.NextIndex = 0;
        Dirty(ent);
    }

    private void TryMark(EntityUid target, MapCoordinates position, Vector2 direction, DamageSpecifier damage, EntityUid shot)
    {
        if (!_timing.IsFirstTimePredicted || direction.LengthSquared() < 0.0001f)
            return;

        var brute = GetGroupDamage(damage, BruteGroup);
        var burn = GetGroupDamage(damage, BurnGroup);
        if (brute <= 0 && burn <= 0)
            return;

        var type = brute > 0 ? BulletHoleType.Bullet : BulletHoleType.Scorch;
        var (wallPos, wallRot) = _transform.GetWorldPositionRotation(target);
        var localDir = (-wallRot).RotateVec(direction.Normalized());
        var entry = GetEntryPoint((-wallRot).RotateVec(position.Position - wallPos), localDir);

        if (_holesQuery.TryComp(target, out var holes) && _net.IsServer &&
            (type == BulletHoleType.Bullet ? brute : burn) >= holes.MinDamage)
        {
            var offset = entry + localDir * _random.NextFloat(0f, holes.MaxDepth);
            AddHole((target, holes), offset, holes.MaxOffset, type, 0);
        }

        if (_debrisQuery.HasComp(target))
        {
            var normal = MathF.Abs(entry.X) >= MathF.Abs(entry.Y)
                ? new Vector2(MathF.Sign(entry.X), 0f)
                : new Vector2(0f, MathF.Sign(entry.Y));
            if (normal == Vector2.Zero)
                normal = -localDir;

            var coords = new MapCoordinates(wallPos + wallRot.RotateVec(entry), position.MapId);
            RaiseDebris(target, coords, direction, wallRot.RotateVec(normal), type == BulletHoleType.Bullet, shot);
        }
    }

    private static Vector2 GetEntryPoint(Vector2 local, Vector2 dir)
    {
        var tMin = float.NegativeInfinity;
        var tMax = float.PositiveInfinity;
        for (var axis = 0; axis < 2; axis++)
        {
            var p = axis == 0 ? local.X : local.Y;
            var d = axis == 0 ? dir.X : dir.Y;
            if (MathF.Abs(d) < 0.0001f)
            {
                if (MathF.Abs(p) > 0.5f)
                    return Vector2.Clamp(local, new Vector2(-0.5f), new Vector2(0.5f));
                continue;
            }

            var t1 = (-0.5f - p) / d;
            var t2 = (0.5f - p) / d;
            tMin = MathF.Max(tMin, MathF.Min(t1, t2));
            tMax = MathF.Min(tMax, MathF.Max(t1, t2));
        }

        if (tMin > tMax || float.IsInfinity(tMin))
            return Vector2.Clamp(local, new Vector2(-0.5f), new Vector2(0.5f));

        return local + dir * tMin;
    }

    private void AddHole(Entity<BulletHolesComponent> ent, Vector2 offset, float maxOffset, BulletHoleType type, byte variant)
    {
        if (ent.Comp.MaxHoles <= 0)
            return;

        offset = Vector2.Clamp(offset, new Vector2(-maxOffset), new Vector2(maxOffset));
        offset = new Vector2(MathF.Round(offset.X / PixelSize) * PixelSize, MathF.Round(offset.Y / PixelSize) * PixelSize);

        var hole = new BulletHole
        {
            Offset = offset,
            Rotation = type == BulletHoleType.Dent ? Angle.FromDegrees(90 * _random.Next(4)) : _random.NextAngle(),
            Type = type,
            Variant = variant,
        };

        var holes = ent.Comp.Holes;
        if (holes.Count < ent.Comp.MaxHoles)
        {
            holes.Add(hole);
        }
        else
        {
            if (holes.Count > ent.Comp.MaxHoles)
                holes.RemoveRange(ent.Comp.MaxHoles, holes.Count - ent.Comp.MaxHoles);

            holes[ent.Comp.NextIndex % ent.Comp.MaxHoles] = hole;
        }

        ent.Comp.NextIndex = (ent.Comp.NextIndex + 1) % ent.Comp.MaxHoles;
        Dirty(ent);
    }

    private void RaiseDebris(EntityUid target, MapCoordinates coords, Vector2 direction, Vector2 normal, bool debris, EntityUid shot)
    {
        var ev = new ImpactDebrisEvent(GetNetEntity(target), coords, direction.Normalized(), normal, debris);
        var predictingUser = _shooterQuery.CompOrNull(shot)?.Shooter;

        if (_net.IsServer)
        {
            var filter = Filter.Pvs(coords);
            if (predictingUser != null)
                filter.RemovePlayerByAttachedEntity(predictingUser.Value);
            RaiseNetworkEvent(ev, filter);
        }
        else if (predictingUser != null && predictingUser == _player.LocalEntity)
        {
            RaiseLocalEvent(ev);
        }
    }

    private FixedPoint2 GetGroupDamage(DamageSpecifier damage, ProtoId<DamageGroupPrototype> group)
    {
        if (!_proto.Resolve(group, out var proto) || !damage.TryGetDamageInGroup(proto, out var total))
            return FixedPoint2.Zero;

        return total;
    }
}

[Serializable, NetSerializable]
public sealed class ImpactDebrisEvent(NetEntity target, MapCoordinates coordinates, Vector2 direction, Vector2 normal, bool debris) : EntityEventArgs
{
    public readonly NetEntity Target = target;
    public readonly MapCoordinates Coordinates = coordinates;
    public readonly Vector2 Direction = direction;
    public readonly Vector2 Normal = normal;
    public readonly bool Debris = debris;
}
