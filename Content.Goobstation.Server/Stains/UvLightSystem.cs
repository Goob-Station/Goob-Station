using System.Numerics;
using Content.Goobstation.Server.Contamination;
using Content.Goobstation.Shared.Contamination;
using Content.Goobstation.Shared.Stains;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Stains;

public sealed partial class UvLightSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPointLightSystem _light = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StainSystem _stains = default!;
    [Dependency] private ContaminationSystem _contamination = default!;

    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(0.5);
    private const float DisinfectPerScan = 0.03f;

    private readonly List<(MapCoordinates Position, Vector2 Facing, UvLightComponent Light)> _lights = new();
    private TimeSpan _nextScan;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextScan)
            return;

        _nextScan = now + ScanInterval;

        _lights.Clear();
        var lights = EntityQueryEnumerator<UvLightComponent, TransformComponent>();
        while (lights.MoveNext(out var uid, out var uv, out var xform))
        {
            if (!_light.TryGetLight(uid, out var light) || !light.Enabled)
                continue;

            _lights.Add((_transform.GetMapCoordinates(xform), _transform.GetWorldRotation(xform).ToWorldVec(), uv));
        }

        if (_lights.Count == 0)
            return;

        var query = EntityQueryEnumerator<StainableComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var stain, out var xform))
        {
            if (stain.ResidueDna.Count == 0)
                continue;

            var position = _transform.GetMapCoordinates(xform);
            foreach (var (origin, facing, uv) in _lights)
            {
                if (!UvBeam.Contains(origin, facing, uv, position))
                    continue;

                _stains.RevealDna((uid, stain));
                break;
            }
        }

        var germs = EntityQueryEnumerator<ContaminationComponent, TransformComponent>();
        while (germs.MoveNext(out var uid, out _, out var xform))
        {
            var position = _transform.GetMapCoordinates(xform);
            foreach (var (origin, facing, uv) in _lights)
            {
                if (!UvBeam.Contains(origin, facing, uv, position))
                    continue;

                _contamination.Disinfect(uid, DisinfectPerScan);
                break;
            }
        }
    }
}
