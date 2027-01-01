using System.Numerics;
using Content.Goobstation.Common.CCVar;
using Robust.Client.Audio;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Audio.Propagation;

public sealed partial class SoundPropagationSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly TimeSpan RebuildInterval = TimeSpan.FromSeconds(0.25);

    private const float OcclusionPerCost = 0.01f;
    private const float MaxOcclusion = MaxCost * OcclusionPerCost;
    private const float MinDistance = 0.1f;

    private bool _enabled;
    private float _maxRayLength;

    private bool _valid;
    private EntityUid _grid;
    private MapId _mapId;
    private Vector2i _origin;
    private Vector2 _listenerLocal;
    private Matrix3x2 _worldToGrid;
    private float _tileSize = 1f;
    private TimeSpan _nextRebuild;

    public float ExtraOcclusion { get; set; }

    public AcousticRoom Room { get; private set; }

    public override void Initialize()
    {
        base.Initialize();

        UpdatesOutsidePrediction = true;
        UpdatesBefore.Add(typeof(AudioSystem));

        Subs.CVar(_cfg, GoobCVars.SoundPropagation, value => _enabled = value, true);
        Subs.CVar(_cfg, CVars.AudioRaycastLength, value => _maxRayLength = value, true);

        _audio.GetOcclusionOverride += GetOcclusion;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _audio.GetOcclusionOverride -= GetOcclusion;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var listener = _audio.GetListenerCoordinates();
        if (listener.MapId == MapId.Nullspace || !_map.TryFindGridAt(listener, out var gridUid, out var grid))
        {
            _valid = false;
            Room = default;
            return;
        }

        _worldToGrid = _transform.GetInvWorldMatrix(gridUid);
        _listenerLocal = Vector2.Transform(listener.Position, _worldToGrid) / grid.TileSize;
        var tile = ToTile(_listenerLocal);

        if (_valid && _grid == gridUid && _origin == tile && _timing.RealTime < _nextRebuild)
            return;

        _grid = gridUid;
        _mapId = listener.MapId;
        _origin = tile;
        _tileSize = grid.TileSize;
        _nextRebuild = _timing.RealTime + RebuildInterval;

        Flood((gridUid, grid));
        _valid = true;
    }

    private static Vector2i ToTile(Vector2 position)
    {
        return new Vector2i((int) MathF.Floor(position.X), (int) MathF.Floor(position.Y));
    }

    private float GetOcclusion(MapCoordinates listener, Vector2 delta, float distance, EntityUid? ignored)
    {
        if (distance < MinDistance)
            return ExtraOcclusion;

        if (!_enabled || !_valid || listener.MapId != _mapId)
            return GetRayOcclusion(listener, delta, distance, ignored) + ExtraOcclusion;

        var source = Vector2.Transform(listener.Position + delta, _worldToGrid) / _tileSize;
        var offset = ToTile(source) - _origin;
        if (!InWindow(offset))
            return GetRayOcclusion(listener, delta, distance, ignored) + ExtraOcclusion;

        var index = ToIndex(offset);
        if (_cost[index] == Unreached)
            return MaxOcclusion + ExtraOcclusion;

        var direct = (source - _listenerLocal).Length() * StepCost;
        var cost = _cost[index] - _barrier[index] - direct;
        return Math.Clamp(cost * OcclusionPerCost, 0f, MaxOcclusion) + ExtraOcclusion;
    }

    private float GetRayOcclusion(MapCoordinates listener, Vector2 delta, float distance, EntityUid? ignored)
    {
        var ray = new CollisionRay(listener.Position, delta / distance, _audio.OcclusionCollisionMask);
        return _physics.IntersectRayPenetration(listener.MapId, ray, MathF.Min(distance, _maxRayLength), ignored);
    }
}
