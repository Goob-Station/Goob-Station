using System.Numerics;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Projectiles;
using Robust.Client.Graphics;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Rendering.Clouds;

public sealed partial class CloudVisualsSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly ProtoId<ShaderPrototype> SmokeShader = "SmokeCloud";
    private static readonly TimeSpan SolidRefresh = TimeSpan.FromSeconds(0.5);

    private const float MinWakeSpeed = 0.3f;
    private const float MaxWakeDistance = 1f;
    private const float MinShotSpeed = 5f;
    private const float MaxShotDistance = 8f;
    private const float Reach = 1f;

    public readonly Dictionary<EntityUid, SmokeGrid> Smoke = new();

    private readonly List<EntityUid> _clearedGrids = new();
    private TimeSpan _nextSolidRefresh;

    private void MarkSmoke(EntityUid grid, Vector2i tile, float density, Color color)
    {
        if (!Smoke.TryGetValue(grid, out var smoke))
            Smoke[grid] = smoke = new SmokeGrid(index => IsSolid(grid, index), _proto.Index(SmokeShader).InstanceUnique());

        smoke.Simulation.Mark(tile, density, color);
    }

    private void UpdateSmoke(float frameTime)
    {
        if (Smoke.Count == 0)
            return;

        var refreshSolids = _timing.RealTime >= _nextSolidRefresh;
        if (refreshSolids)
            _nextSolidRefresh = _timing.RealTime + SolidRefresh;

        _clearedGrids.Clear();
        foreach (var (uid, smoke) in Smoke)
        {
            if (!TryComp(uid, out MapGridComponent? grid))
            {
                _clearedGrids.Add(uid);
                continue;
            }

            if (refreshSolids)
                smoke.Simulation.RefreshSolids();

            if (frameTime > 0f)
                StirSmoke((uid, grid), smoke, frameTime);

            smoke.Simulation.Update(frameTime);
            if (smoke.Simulation.Tiles.Count == 0)
                _clearedGrids.Add(uid);
        }

        foreach (var uid in _clearedGrids)
        {
            Smoke[uid].Dispose();
            Smoke.Remove(uid);
        }
    }

    private void StirSmoke(Entity<MapGridComponent> grid, SmokeGrid smoke, float frameTime)
    {
        var map = Transform(grid).MapID;
        var inverse = _transform.GetInvWorldMatrix(grid.Owner);
        var bounds = smoke.Simulation.Bounds;
        var area = new Box2(bounds.Left, bounds.Bottom, bounds.Right, bounds.Top).Enlarged(Reach);

        var mobs = EntityQueryEnumerator<MobStateComponent, PhysicsComponent, TransformComponent>();
        while (mobs.MoveNext(out var uid, out _, out var body, out var xform))
        {
            if (xform.MapID != map || !body.CanCollide)
                continue;

            var position = Vector2.Transform(_transform.GetWorldPosition(xform), inverse) / grid.Comp.TileSize;
            if (!area.Contains(position)
                || _container.IsEntityOrParentInContainer(uid)
                || !smoke.TryTrack(uid, position, out var previous))
                continue;

            var distance = (position - previous).Length();
            if (distance <= MaxWakeDistance && distance >= MinWakeSpeed * frameTime)
                smoke.Simulation.AddWake(previous, position, (position - previous) / frameTime, frameTime);
        }

        var projectiles = EntityQueryEnumerator<ProjectileComponent, TransformComponent>();
        while (projectiles.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID != map)
                continue;

            var position = Vector2.Transform(_transform.GetWorldPosition(xform), inverse) / grid.Comp.TileSize;
            if (!smoke.TryTrack(uid, position, out var previous))
                continue;

            var distance = (position - previous).Length();
            if (distance > MaxShotDistance || distance < MinShotSpeed * frameTime)
                continue;

            var path = new Box2(Vector2.Min(previous, position), Vector2.Max(previous, position));
            if (area.Intersects(path))
                smoke.Simulation.AddShot(previous, position);
        }

        smoke.EndTracking();
    }

    private bool IsSolid(EntityUid gridUid, Vector2i tile)
    {
        if (!TryComp(gridUid, out MapGridComponent? grid))
            return false;

        var anchored = _map.GetAnchoredEntities(gridUid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (TryComp(uid.Value, out PhysicsComponent? body)
                && body is { CanCollide: true, Hard: true }
                && (body.CollisionLayer & (int) (CollisionGroup.Impassable | CollisionGroup.HighImpassable)) != 0)
                return true;
        }

        return false;
    }

    private void DisposeSmoke()
    {
        foreach (var smoke in Smoke.Values)
        {
            smoke.Dispose();
        }

        Smoke.Clear();
    }
}
