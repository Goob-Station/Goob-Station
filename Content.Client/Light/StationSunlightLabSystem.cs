// SPDX-License-Identifier: AGPL-3.0-or-later

using System.IO;
using System.Numerics;
using Content.Client.Light.EntitySystems;
using Content.Client.Viewport;
using Content.Shared.CCVar;
using Content.Shared.Light;
using Robust.Client.Graphics;
using Robust.Client.State;
using Robust.Shared.Configuration;
using Robust.Shared.Profiling;
using Robust.Shared.ContentPack;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using SixLabors.ImageSharp;

namespace Content.Client.Light;

/// <summary>Captures actual viewport pixels when the local lab requests a frame.</summary>
public sealed partial class StationSunlightLabSystem : EntitySystem
{
    internal static readonly ResPath Output = new("/sunlight-lab");
    [Dependency] private readonly IClyde _clyde = default!;
    [Dependency] private readonly IResourceManager _resources = default!;
    [Dependency] private readonly IStateManager _states = default!;
    [Dependency] private readonly IEyeManager _eye = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly PlanetLightSystem _sunlight = default!;

    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly ProfManager _prof = default!;

    private StationSunlightLabProfile? _profile;
    private string? _profileLabel;
    private TimeSpan _pollProfile;
    private TimeSpan? _finishProfile;
    private TimeSpan? _coreCapture;

    private bool _enabled;
    private bool _includeMasks;
    private string? _nextCapture;
    private TimeSpan _nextFrame;
    private const int SweepFrames = 129;
    private int _sweepFrame = SweepFrames;

    internal void Start(bool masks)
    {
        _resources.UserData.CreateDir(Output);
        _includeMasks = masks;
        _enabled = true;
    }

    public override void Initialize()
    {
        SubscribeNetworkEvent<StationSunlightLabEvent>(OnStage);
        var option = _cfg.GetCVar(CCVars.StationSunlightLabCapture);
        if (option != 0)
            Start(option == 2);
    }

    // Gate image captures behind client opt-in so normal play never writes diagnostic files.
    private void OnStage(StationSunlightLabEvent ev)
    {
        if (!_enabled)
            return;

        if (!ev.Capture)
        {
            HandleProfileStage(ev);
            return;
        }

        if (ev.Sweep)
        {
            _sweepFrame = 0;
            _nextFrame = _timing.RealTime;
            return;
        }

        // Never use a server-provided path as a file name.
        _nextCapture = ev.Label switch
        {
            "angle-00" => "angle-00",
            "angle-20" => "angle-20",
            "angle-45" => "angle-45",
            "angle-70" => "angle-70",
            _ => null,
        };
    }

    private void HandleProfileStage(StationSunlightLabEvent ev)
    {
        // Only the fixed lab labels can become file names.
        if (ev.Label is not ['v', 'i', 'e', 'w', 's', '1' or '8', '-', ..] ||
            !(ev.Label.Length is 13 or 14) ||
            ev.Label[7..^2] is not ("on-r" or "off-r") ||
            !char.IsAsciiDigit(ev.Label[^2]) || !char.IsAsciiDigit(ev.Label[^1]))
            return;

        switch (ev.ProfileAction)
        {
            case 1:
                _cfg.SetCVar(Robust.Shared.CVars.ProfBufferSize, 262144);
                _cfg.SetCVar(Robust.Shared.CVars.ProfIndexSize, 4096);
                _cfg.SetCVar(Robust.Shared.CVars.ProfEnabled, true);
                if (ev.Label == "views1-on-r01")
                    _coreCapture = _timing.RealTime + TimeSpan.FromSeconds(5);
                break;
            case 2 when _profile == null:
                _profile = new StationSunlightLabProfile(_prof, server: false);
                _profileLabel = ev.Label;
                Log.Info($"SUNLIGHT_LAB_SCREEN {_clyde.ScreenSize}");
                _pollProfile = _timing.RealTime + TimeSpan.FromSeconds(0.75);
                break;
            case 3 when _profile != null && ev.Label == _profileLabel:
                _profile.Read();
                // Timestamp queries are returned asynchronously. Keep harvesting them briefly
                // without adding CPU frames from outside the measured interval.
                _finishProfile = _timing.RealTime + TimeSpan.FromSeconds(0.5);
                break;
        }
    }

    private void UpdateProfile()
    {
        if (_profile == null)
            return;

        if (_finishProfile is { } finish)
        {
            if (_timing.RealTime < finish)
                return;

            _profile.Read(readCpu: false);
            var frames = _profile.Save(_resources.UserData, Output / $"client-{_profileLabel}.csv");
            Log.Info($"SUNLIGHT_LAB_PROFILE_END {_profileLabel} frames={frames} lost={_profile.LostSamples}");
            _profile = null;
            _profileLabel = null;
            _finishProfile = null;
            _cfg.SetCVar(Robust.Shared.CVars.ProfEnabled, false);
        }
        else if (_timing.RealTime >= _pollProfile)
        {
            _profile.Read();
            _pollProfile = _timing.RealTime + TimeSpan.FromSeconds(0.75);
        }
    }

    public override void FrameUpdate(float frameTime)
    {
        if (!_enabled || _states.CurrentState is not IMainViewportState state)
            return;

        UpdateProfile();
        if (_coreCapture is { } capture && _timing.RealTime >= capture)
        {
            _coreCapture = null;
            state.Viewport.Viewport.Screenshot(image =>
            {
                using var file = _resources.UserData.Open(Output / "core-view.png", FileMode.Create, FileAccess.Write, FileShare.None);
                image.SaveAsPng(file);
                image.Dispose();
            });
        }

        var screenshot = _nextCapture;
        if (screenshot == null && _sweepFrame < SweepFrames && _timing.RealTime >= _nextFrame)
        {
            screenshot = $"sweep-{_sweepFrame++:D3}";
            _nextFrame += TimeSpan.FromSeconds(0.125);
        }
        if (screenshot == null)
            return;

        _nextCapture = null;
        var eye = _eye.CurrentEye;
        eye.Zoom = new Vector2(2.55f);
        var camera = eye.Position.Position;
        var pixelsPerTile = 32f * state.Viewport.Viewport.CurrentRenderScale / eye.Zoom.X;
        var direction = _sunlight.GetStationSunlight()?.Direction;
        if (_includeMasks && !screenshot.StartsWith("sweep-", StringComparison.Ordinal))
            _sunlight.CaptureLabMask(screenshot, _resources.UserData);
        state.Viewport.Viewport.Screenshot(image =>
        {
            using var file = _resources.UserData.Open(Output / $"{screenshot}.png", FileMode.Create, FileAccess.Write, FileShare.None);
            image.SaveAsPng(file);
            Log.Info($"SUNLIGHT_LAB_CAPTURE {screenshot} direction={direction} camera={camera} pxPerTile={pixelsPerTile} size={image.Width}x{image.Height}");
            image.Dispose();
        });
    }
}
