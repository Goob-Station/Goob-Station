using Robust.Shared.Timing;
using System.Numerics;
using System.Runtime.CompilerServices;
using Robust.Shared.Containers;

namespace Content.Goobstation.Shared.Orbiting;

/// <summary>
/// Handles orbiting entities around a target. Position is derived from the time since the orbit started, so it is fully predicted.
/// </summary>
public sealed partial class OrbitingSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<OrbitingComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var orbit, out var xform))
        {
            if (xform.ParentUid != orbit.Target || _container.IsEntityInContainer(uid)) // To prevent clunky behaviour
            {
                RemCompDeferred<OrbitingComponent>(uid);
                continue;
            }

            _xform.SetLocalPosition(uid, GetOffset(orbit), xform);
        }
    }

    /// <summary>
    /// Starts (or restarts) an entity orbiting a target.
    /// </summary>
    public void StartOrbit(EntityUid orbiter, EntityUid target, float startAngle, float? maxRadius = null, float? growSpeed = null, float? rotationSpeed = null)
    {
        if (Transform(orbiter).ParentUid != target)
        {
            _xform.SetParent(orbiter, target);
        }

        var orbit = EnsureComp<OrbitingComponent>(orbiter);
        orbit.Target = target;
        orbit.StartAngle = startAngle;
        orbit.StartTime = _timing.CurTime;
        orbit.MaxRadius = maxRadius ?? orbit.MaxRadius;
        orbit.GrowSpeed = growSpeed ?? orbit.GrowSpeed;
        orbit.RotationSpeed = rotationSpeed ?? orbit.RotationSpeed;
        Dirty(orbiter, orbit);
    }

    private Vector2 GetOffset(OrbitingComponent orbit)
    {
        var elapsed = (float) (_timing.CurTime - orbit.StartTime).TotalSeconds;
        var radius = MathF.Min(orbit.GrowSpeed * elapsed, orbit.MaxRadius);
        var angle = orbit.StartAngle + orbit.RotationSpeed * elapsed;

        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
    }
}
