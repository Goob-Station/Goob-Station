// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Numerics;
using Content.Server.Administration;
using Content.Server.GameTicking;
using Content.Server.Solar.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Content.Shared.Light;
using Content.Shared.Maps;
using Content.Shared.Station;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Console;
using Robust.Shared.ContentPack;
using Robust.Shared.Profiling;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.Light.EntitySystems;

/// <summary>Builds and drives a deterministic staging scene from a dedicated local server console.</summary>
public sealed partial class StationSunlightLabSystem : EntitySystem
{
    private static readonly ResPath ProfilePath = new("/sunlight-lab");
    private static readonly (int Views, bool Enabled)[] Scenarios = [(1, true), (1, false), (8, true), (8, false)];
    private static readonly ProtoId<GameMapPrototype> Core = "Core";
    private static readonly int[] Angles = [0, 20, 45, 70];
    private static readonly string[] Rows =
    [
        "Window", "Window", "Window", "Window", "Window",
        "PlasmaWindow", "PlasmaWindow", "PlasmaWindow", "PlasmaWindow", "PlasmaWindow", "PlasmaWindow",
        "UraniumWindow", "UraniumWindow", "UraniumWindow", "UraniumWindow", "UraniumWindow", "UraniumWindow",
        "PlasmaWindow", "PlasmaWindow", "PlasmaWindow",
        "UraniumWindow", "UraniumWindow", "UraniumWindow",
        "Window", "Window", "Window", "Window", "Window", "Window",
    ];

    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPlayerManager _players = default!;
    [Dependency] private readonly ITileDefinitionManager _tiles = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedEyeSystem _eyes = default!;
    [Dependency] private readonly SharedViewSubscriberSystem _views = default!;
    [Dependency] private readonly MapLoaderSystem _loader = default!;
    [Dependency] private readonly MetaDataSystem _metadata = default!;
    [Dependency] private readonly StationSystem _stations = default!;
    [Dependency] private readonly GameTicker _ticker = default!;
    [Dependency] private readonly PowerSolarSystem _solar = default!;

    [Dependency] private readonly ProfManager _prof = default!;
    [Dependency] private readonly IResourceManager _resources = default!;

    private StationSunlightLabProfile? _profile;
    private string? _phaseLabel;
    private TimeSpan _pollProfile;

    private string? _mode;
    private ICommonSession? _viewer;
    private EntityUid _camera;
    private EntityUid _shuttle;
    private Entity<MapGridComponent> _main;
    private MapId _mapId;
    private TimeSpan _started;
    private TimeSpan _next;
    private int _step;
    private readonly List<EntityUid> _extraViews = new();
    private Vector2[] _coreViews = [];

    // Isolate deterministic angle and camera overrides to local showcase servers.
    internal void Start(string mode, int duration, int repeats)
    {
        if (_mode != null)
            throw new InvalidOperationException("Restart the dedicated server to run the lab again.");

        if (_cfg.GetCVar(Robust.Shared.CVars.NetBindTo) != "127.0.0.1")
            throw new InvalidOperationException("The sunlight lab requires net.bindto=127.0.0.1.");

        if (mode == "core" && !_prof.IsEnabled)
            throw new InvalidOperationException("Start the profiling build with prof.enabled=true.");

        _duration = duration;
        _repeats = repeats;
        if (mode == "glass")
            LoadLab();
        else
            LoadCore();

        _mode = mode;
        _cfg.SetCVar(CCVars.StationSunlight, true);
        _cfg.SetCVar(CCVars.StationSunlightRender, true);
        _cfg.SetCVar(CCVars.StationSunlightGlass, true);
        _cfg.SetCVar(CCVars.SunAngularSpeed, 0f);
        SetAngle(0);
        Log.Info($"SUNLIGHT_LAB_READY {mode}");
    }

    private void LoadLab()
    {
        // Generate the staging scene from a single layout so sweeps and showcases use identical geometry.
        BuildLab();

        _stations.InitializeNewStation(new StationConfig
        {
            StationPrototype = "TestStation",
            StationComponentOverrides = new(),
        }, [_main.Owner, _shuttle]);
    }

    private void BuildLab()
    {
        _map.CreateMap(out _mapId);
        _map.SetAmbientLight(_mapId, new Color(0.075f, 0.075f, 0.075f, 1f));
        // Create both demo grids through the same map system that initialized the scene.
        _main = _map.CreateGridEntity(_mapId);
        var shuttle = _map.CreateGridEntity(_mapId);
        _shuttle = shuttle.Owner;
        _metadata.SetEntityName(_main, "Glass test deck");
        _metadata.SetEntityName(shuttle, "Rotating glass shuttle");
        var floor = new Tile(_tiles["FloorSteelMono"].TileId);
        Fill(_main, 0, 0, 44, 34, floor);
        Fill(shuttle, -2, -2, 5, 5, floor);
        _transform.SetWorldPosition(shuttle, new Vector2(47.5f, 25.5f));

        for (var i = 0; i < Rows.Length; i++)
            SpawnOn(_main, Rows[i], 5, 2 + i);
        for (var y = 3; y < 8; y++)
            SpawnOn(_main, "UraniumWindow", 18, y);
        for (var y = 12; y < 19; y++)
            SpawnOn(_main, "WallSolid", 23, y);
        for (var x = 9; x < 16; x++)
            SpawnOn(_main, "WallSolid", x, 32);
        for (var y = -2; y <= 2; y++)
            SpawnOn(shuttle, y < 0 ? "PlasmaWindow" : "UraniumWindow", -2, y);
        SpawnOn(shuttle, "WallSolid", 1, 0);
    }

    private void Fill(Entity<MapGridComponent> grid, int left, int bottom, int width, int height, Tile floor)
    {
        var tiles = new List<(Vector2i, Tile)>(width * height);
        for (var y = bottom; y < bottom + height; y++)
        for (var x = left; x < left + width; x++)
            tiles.Add((new Vector2i(x, y), floor));
        _map.SetTiles(grid, grid.Comp, tiles);
    }

    private void SpawnOn(EntityUid grid, string prototype, int x, int y)
    {
        SpawnAttachedTo(prototype, new EntityCoordinates(grid, x + 0.5f, y + 0.5f));
    }

    private void SetAngle(float degrees)
    {
        var direction = Angle.FromDegrees(degrees).RotateVec(Vector2.UnitX);
        _solar.TowardsSun = (-direction).ToWorldAngle();
    }

    private void AttachCamera(ICommonSession session)
    {
        var position = _mode == "glass" ? new Vector2(24f, 16.5f) : _coreViews[0];
        _camera = SpawnAttachedTo(null, new EntityCoordinates(_main.Owner, position));
        var eye = AddComp<EyeComponent>(_camera);
        _eyes.SetDrawFov(_camera, false, eye);
        _eyes.SetPvsScale((_camera, eye), _mode == "glass" ? 2.6f : 1f);
        if (!_players.SetAttachedEntity(session, _camera))
            throw new InvalidOperationException("Failed to attach the lab camera.");
        _ticker.PlayerJoinGame(session, silent: true);
    }

    public override void Update(float frameTime)
    {
        if (_mode == null)
            return;

        if (_viewer == null)
        {
            _viewer = _players.Sessions.FirstOrDefault(session => session.Status == SessionStatus.InGame
                && session.Name == "SunlightLab");
            if (_viewer == null)
                return;
            AttachCamera(_viewer);
            _started = _timing.RealTime;
            _next = _started + TimeSpan.FromSeconds(4);
        }
        if (_viewer.Status != SessionStatus.InGame)
            return;

        if (_mode == "core")
        {
            UpdateBenchmark(_viewer);
            return;
        }

        if (_step == 10)
        {
            var elapsed = Math.Max(0, (_timing.RealTime - _started).TotalSeconds);
            _transform.SetLocalRotation(_shuttle, Angle.FromDegrees(elapsed * 22.5));
        }

        if (_timing.RealTime < _next)
            return;

        if (_step < Angles.Length * 2)
        {
            var angle = Angles[_step / 2];
            if (_step % 2 == 0)
            {
                SetAngle(angle);
                Log.Info($"SUNLIGHT_LAB_ANGLE {angle}");
                _next = _timing.RealTime + TimeSpan.FromSeconds(1.25);
            }
            else
            {
                RaiseNetworkEvent(new StationSunlightLabEvent($"angle-{angle:D2}", true), _viewer);
                _next = _timing.RealTime + TimeSpan.FromSeconds(0.9);
            }
            _step++;
        }
        else if (_step == 8)
        {
            SetAngle(0);
            _step++;
            _next = _timing.RealTime + TimeSpan.FromSeconds(1.25);
        }
        else if (_step == 9)
        {
            _cfg.SetCVar(CCVars.SunAngularSpeed, 22.5f);
            _started = _timing.RealTime;
            _next = _started + TimeSpan.FromSeconds(16.5);
            RaiseNetworkEvent(new StationSunlightLabEvent("sweep", true, true), _viewer);
            _step++;
        }
        else if (_step == 10)
        {
            _cfg.SetCVar(CCVars.SunAngularSpeed, 0f);
            Log.Info("SUNLIGHT_LAB_DONE");
            _step = 90;
        }
    }

    private int _duration;
    private int _repeats;

    private void LoadCore()
    {
        var id = new MapId(814);
        var grids = _ticker.LoadGameMapWithId(_prototypes.Index(Core), id);
        _mapId = id;
        if (!_map.IsInitialized(id))
            _map.InitializeMap(id);
        _map.SetPaused(id, false);
        var main = grids.OrderByDescending(x => Comp<MapGridComponent>(x).LocalAABB.Size.LengthSquared()).First();
        _main = (main, Comp<MapGridComponent>(main));
        _coreViews = GetCoreViews();
    }

    private Vector2[] GetCoreViews()
    {
        var tiles = _map.GetAllTiles(_main.Owner, _main.Comp).Select(tile => (Vector2) tile.GridIndices + new Vector2(0.5f)).ToArray();
        var bounds = _main.Comp.LocalAABB;
        Vector2[] targets =
        [
            // Keep the camera beside the reinforced glass on Core's west deck.
            new(-63.5f, -30.5f),
            bounds.Center,
            new(bounds.Left + bounds.Width * 0.23f, bounds.Bottom + bounds.Height * 0.23f),
            new(bounds.Left + bounds.Width * 0.50f, bounds.Bottom + bounds.Height * 0.23f),
            new(bounds.Left + bounds.Width * 0.77f, bounds.Bottom + bounds.Height * 0.23f),
            new(bounds.Left + bounds.Width * 0.77f, bounds.Center.Y),
            new(bounds.Left + bounds.Width * 0.23f, bounds.Bottom + bounds.Height * 0.77f),
            new(bounds.Left + bounds.Width * 0.77f, bounds.Bottom + bounds.Height * 0.77f),
        ];
        return targets.Select(target => tiles.MinBy(tile => Vector2.DistanceSquared(tile, target))).ToArray();
    }

    private void SetViews(ICommonSession viewer, int count)
    {
        foreach (var entity in _extraViews)
        {
            _views.RemoveViewSubscriber(entity, viewer);
            QueueDel(entity);
        }
        _extraViews.Clear();
        if (count == 1)
            return;

        foreach (var position in _coreViews.Skip(1))
        {
            var entity = SpawnAttachedTo(null, new EntityCoordinates(_main.Owner, position));
            _views.AddViewSubscriber(entity, viewer);
            _extraViews.Add(entity);
        }
        Log.Info($"SUNLIGHT_LAB_VIEW_POSITIONS {string.Join(" ", _coreViews)}");
    }

    // Alternate identical view workloads to measure the cost of the sunlight pass itself.
    private void UpdateBenchmark(ICommonSession viewer)
    {
        var now = _timing.RealTime;
        if (_profile != null && now >= _pollProfile)
        {
            _profile.Read();
            _pollProfile = now + TimeSpan.FromSeconds(0.75);
        }

        if (now < _next)
            return;

        if (_step >= Scenarios.Length * _repeats)
        {
            _cfg.SetCVar(Robust.Shared.CVars.ProfEnabled, false);
            Log.Info("SUNLIGHT_LAB_DONE");
            _next = TimeSpan.MaxValue;
            return;
        }

        var (count, enabled) = Scenarios[_step % Scenarios.Length];
        if (_phaseLabel == null)
        {
            _phaseLabel = $"views{count}-{(enabled ? "on" : "off")}-r{_step / Scenarios.Length + 1:D2}";
            SetViews(viewer, count);
            // Use the same trajectory, including the same starting direction, for each run.
            SetAngle(35);
            _cfg.SetCVar(CCVars.SunAngularSpeed, 0.1f);
            _cfg.SetCVar(CCVars.StationSunlight, enabled);
            _cfg.SetCVar(CCVars.StationSunlightRender, enabled);
            _cfg.SetCVar(Robust.Shared.CVars.ProfBufferSize, 262144);
            _cfg.SetCVar(Robust.Shared.CVars.ProfIndexSize, 4096);
            _cfg.SetCVar(Robust.Shared.CVars.ProfEnabled, true);
            _resources.UserData.CreateDir(ProfilePath);
            RaiseNetworkEvent(new StationSunlightLabEvent(_phaseLabel, false, profileAction: 1), viewer);
            _next = now + TimeSpan.FromSeconds(12);
            Log.Info($"SUNLIGHT_LAB_WARMUP {_phaseLabel} camera={_coreViews[0]}");
            return;
        }

        if (_profile == null)
        {
            _profile = new StationSunlightLabProfile(_prof, server: true);
            _pollProfile = now + TimeSpan.FromSeconds(0.75);
            _next = now + TimeSpan.FromSeconds(_duration);
            RaiseNetworkEvent(new StationSunlightLabEvent(_phaseLabel, false, profileAction: 2), viewer);
            Log.Info($"SUNLIGHT_LAB_PROFILE_BEGIN {_phaseLabel}");
            return;
        }

        _profile.Read();
        var samples = _profile.Save(_resources.UserData, ProfilePath / $"server-{_phaseLabel}.csv");
        Log.Info($"SUNLIGHT_LAB_PROFILE_END {_phaseLabel} ticks={samples} lost={_profile.LostSamples}");
        RaiseNetworkEvent(new StationSunlightLabEvent(_phaseLabel, false, profileAction: 3), viewer);
        _profile = null;
        _phaseLabel = null;
        _step++;
        _next = now + TimeSpan.FromSeconds(1.5);
    }

}

[AdminCommand(AdminFlags.Debug)]
public sealed class StationSunlightLabServerCommand : LocalizedCommands
{
    [Dependency] private readonly IEntitySystemManager _systems = default!;

    public override string Command => "sunlight_lab_server";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player != null || args.Length is < 1 or > 3 || args[0] is not ("glass" or "core"))
        {
            shell.WriteError(Help);
            return;
        }

        var duration = args.Length < 2 || !int.TryParse(args[1], out var seconds) ? 60 : Math.Clamp(seconds, 5, 120);
        var repeats = args.Length < 3 || !int.TryParse(args[2], out var count) ? 3 : Math.Clamp(count, 1, 5);
        _systems.GetEntitySystem<StationSunlightLabSystem>().Start(args[0], duration, repeats);
    }
}
