// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Server.Solar.EntitySystems;
using Content.Server.Station.Components;
using Content.Server.Station.Events;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Light;
using Content.Shared.Light.Components;
using Content.Shared.Parallax.Biomes;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Player;
using Robust.Shared.Profiling;
using Robust.Shared.Timing;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Content.Server.Light.EntitySystems;

public sealed partial class StationSunlightSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly SharedMapSystem _maps = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly IPlayerManager _players = default!;
    [Dependency] private readonly PowerSolarSystem _solar = default!;
    [Dependency] private readonly ProfManager _prof = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    // Cap snapshot work for fast sweeps and still refresh stopped suns when occluders move.
    private const float MinUpdateInterval = 1f / 12f;
    private const float MaxUpdateInterval = 0.2f;
    private const float DegreesPerSnapshot = 0.01f;
    private const float ViewPadding = 6f;
    private const float MaxViewRadius = 64f;
    private const float GridPadding = 4f;

    private readonly HashSet<EntityUid> _stationMaps = new();
    private readonly HashSet<ICommonSession> _litSessions = new();
    private readonly Dictionary<NetEntity, MapSunlight> _mapSunlight = new();
    private readonly List<(ICommonSession Session, List<SunlightRegion> Regions)> _requests = new();

    private Matrix3x2 _worldToSun;
    private Vector2 _direction;
    private float _viewRadius;
    private float _elapsed = MaxUpdateInterval;
    private TimeSpan _sampleTime;
    private Angle _sampleAngularVelocity;
    internal TimeSpan LastSnapshotCpuTime { get; private set; }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationPostInitEvent>(OnStationPostInit);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        _transform.OnGlobalMoveEvent += OnGridMoved;
        UpdatesAfter.Add(typeof(PowerSolarSystem));
    }

    public override void Shutdown()
    {
        _transform.OnGlobalMoveEvent -= OnGridMoved;
        base.Shutdown();
    }

    // Keep the directional station pass off biome stations with their own lighting model.
    private void OnStationPostInit(ref StationPostInitEvent ev)
    {
        if (HasComp<StationBiomeComponent>(ev.Station))
            return;

        foreach (var grid in ev.Station.Comp.Grids)
        {
            if (Transform(grid).MapUid is not { } map || !_stationMaps.Add(map))
                continue;

            // Replicate the map scope separately so environment previews survive a paused sunlight calculation.
            EnsureComp<StationSunlightEnvironmentComponent>(map);
        }
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _stationMaps.Clear();
        _movingUntil.Clear();
        ClearSunlight();
    }

    // Notify clients immediately when coverage ends so they do not wait out the stale snapshot timeout.
    private void ClearSunlight()
    {
        var clear = new StationSunlightEvent(Vector2.Zero, []);
        foreach (var session in _litSessions)
        {
            if (session.Status == SessionStatus.InGame)
                RaiseNetworkEvent(clear, session);
        }

        _litSessions.Clear();
        _mapSunlight.Clear();
        _requests.Clear();
        _elapsed = MaxUpdateInterval;
    }

    public override void Update(float frameTime)
    {
        using var profile = _prof.IsEnabled ? _prof.Group(StationSunlightLabProfile.ServerGroup) : (ProfManager.GroupGuard?) null;
        if (!_cfg.GetCVar(CCVars.StationSunlight))
        {
            if (_litSessions.Count != 0 || _requests.Count != 0)
                ClearSunlight();

            return;
        }

        _elapsed = Math.Min(_elapsed + frameTime, MaxUpdateInterval);
        var speed = Math.Abs(_solar.SunAngularVelocity.Degrees);
        var interval = Math.Clamp(DegreesPerSnapshot / speed, MinUpdateInterval, MaxUpdateInterval);
        if (_elapsed < interval || _stationMaps.Count == 0)
            return;

        _prof.WriteValue(StationSunlightLabProfile.SnapshotCounter, 1);
        var tickStart = Stopwatch.GetTimestamp();
        BeginUpdate();
        SendUpdates();
        LastSnapshotCpuTime = Stopwatch.GetElapsedTime(tickStart);
    }

    // Group recipient regions before collecting contours so multiple players sharing a map reuse the expensive sweep.
    private void BeginUpdate()
    {
        _elapsed = 0f;
        _mapSunlight.Clear();
        _litSessions.RemoveWhere(session => session.Status != SessionStatus.InGame);
        _stationMaps.RemoveWhere(map => Deleted(map));
        _sampleTime = _timing.CurTime;
        _sampleAngularVelocity = _solar.SunAngularVelocity;
        _predictMovingGrids = _cfg.GetCVar(CCVars.StationSunlightPrediction);
        _filterGlass = _cfg.GetCVar(CCVars.StationSunlightGlass);
        foreach (var (grid, until) in _movingUntil)
        {
            if (_sampleTime >= until || Deleted(grid))
                _movingUntil.Remove(grid);
        }

        // Solar panels look towards the sun. Incoming light travels in the opposite direction.
        _direction = -_solar.TowardsSunVector;
        var across = new Vector2(-_direction.Y, _direction.X);
        _worldToSun = new Matrix3x2(_direction.X, across.X, _direction.Y, across.Y, 0f, 0f);
        _viewRadius = Math.Max(_cfg.GetCVar(CCVars.NetMaxUpdateRange), _cfg.GetCVar(CCVars.NetPvsPriorityRange)) / 2f;

        foreach (var session in _players.Sessions)
        {
            if (session.Status != SessionStatus.InGame)
                continue;

            var regions = new List<SunlightRegion>();
            if (session.AttachedEntity is { } viewer)
                AddRegion(viewer, regions);

            foreach (var subscription in session.ViewSubscriptions)
            {
                if (subscription != session.AttachedEntity)
                    AddRegion(subscription, regions);
            }

            if (regions.Count != 0 || _litSessions.Contains(session))
                _requests.Add((session, regions));
        }

        foreach (var map in _mapSunlight.Values)
            PrepareContours(map);
    }

    // Send each client only its receiver regions so daytime geometry scales with active views.
    private void SendUpdates()
    {
        foreach (var (session, regions) in _requests)
        {
            if (session.Status != SessionStatus.InGame)
                continue;

            for (var i = 0; i < regions.Count; i++)
                regions[i] = ClipRegion(regions[i]);

            if (regions.Count > 0)
                _litSessions.Add(session);
            else
                _litSessions.Remove(session);

            RaiseNetworkEvent(new StationSunlightEvent(_direction, regions.ToArray(),
                _sampleTime, _sampleAngularVelocity, GetRecipientProjections(regions)), session);
        }

        _requests.Clear();
    }

    // Use the real eye and subscribed cameras so remote views receive their own shadow geometry.
    private void AddRegion(EntityUid viewer, List<SunlightRegion> regions)
    {
        if (!TryComp<TransformComponent>(viewer, out var xform) || xform.MapUid is not { } map
            || !_stationMaps.Contains(map) || HasComp<BiomeComponent>(map) || HasComp<LightCycleComponent>(map))
            return;

        var center = _transform.GetWorldPosition(xform);
        var radius = _viewRadius;
        if (TryComp<EyeComponent>(viewer, out var eye))
        {
            center += eye.Offset;
            radius *= eye.PvsScale;
        }

        radius = Math.Min(radius + ViewPadding, MaxViewRadius);
        var bounds = Box2.CenteredAround(center, new Vector2(radius * 2f));
        var projected = _worldToSun.TransformBox(bounds);
        var netMap = GetNetEntity(map);
        if (!_mapSunlight.TryGetValue(netMap, out var sunlight))
        {
            sunlight = new MapSunlight(xform.MapID, projected);
            _mapSunlight.Add(netMap, sunlight);
        }

        sunlight.Bounds = sunlight.Bounds.Union(projected);
        if (_predictMovingGrids)
            sunlight.ViewBounds.Add(bounds);

        regions.Add(new SunlightRegion(netMap, bounds, []));
    }

    private sealed class MapSunlight(MapId mapId, Box2 bounds)
    {
        public readonly MapId MapId = mapId;
        public readonly HashSet<Box2> ViewBounds = new();
        public readonly List<ProjectionSource> ProjectionSources = new();
        public readonly HashSet<EntityUid> MovingGrids = new();
        public NetEntity[] MovingGridIds = [];
        public int MovingPolygonCount;
        public Box2 Bounds = bounds;
        public List<SunlightSegment> Envelope = [];
    }

    private readonly record struct SunlightGrid(Entity<BroadphaseComponent?> Broadphase,
        Matrix3x2 ToWorld, Box2 LocalBounds);
}
