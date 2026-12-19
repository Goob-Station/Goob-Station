using System.Numerics;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Orbiting;

/// <summary>
/// Handles orbiting entities around a target. Position is derived from the time since the orbit started, so it is fully predicted.
/// </summary>
public sealed partial class OrbitingSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<OrbitingComponent>();
        while (query.MoveNext(out var uid, out var orbit))
        {
            if (TerminatingOrDeleted(orbit.Target))
            {
                QueueDel(uid);
                continue;
            }

            var targetPos = _xform.GetWorldPosition(orbit.Target);
            _xform.SetWorldPosition(uid, targetPos + GetOffset(orbit));
        }
    }

    /// <summary>
    /// Starts (or restarts) an entity orbiting a target.
    /// </summary>
    public void StartOrbit(EntityUid uid, EntityUid target, float startAngle, float maxRadius, float growSpeed, float rotationSpeed)
    {
        var orbit = EnsureComp<OrbitingComponent>(uid);
        orbit.Target = target;
        orbit.StartAngle = startAngle;
        orbit.StartTime = _timing.CurTime;
        orbit.MaxRadius = maxRadius;
        orbit.GrowSpeed = growSpeed;
        orbit.RotationSpeed = rotationSpeed;
        Dirty(uid, orbit);
    }

    private Vector2 GetOffset(OrbitingComponent orbit)
    {
        var elapsed = (float) (_timing.CurTime - orbit.StartTime).TotalSeconds;
        var radius = MathF.Min(orbit.GrowSpeed * elapsed, orbit.MaxRadius);
        var angle = orbit.StartAngle + orbit.RotationSpeed * elapsed;

        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
    }
}
