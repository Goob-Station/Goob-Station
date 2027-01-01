using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Common.Graphics;
using Content.Shared.CCVar;
using Robust.Client;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Graphics;

public sealed partial class GraphicsPresetManager
{
    [Dependency] private IBaseClient _client = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IPlayerManager _player = default!;

    private static readonly TimeSpan WarmupTime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(5);

    private const float WindowSeconds = 8f;
    private const float MaxFrameSeconds = 1f;
    private const float MinStepGain = 0.1f;
    private const int SlowWindowsToStep = 3;

    private static readonly GraphicsPresetEntry[] Entries =
    {
        new GraphicsPresetEntry<float>(CVars.LightResolutionScale, 0.5f, 0.5f, 0.5f, 1f),
        new GraphicsPresetEntry<bool>(CVars.LightSoftShadows, false, true, true, true),
        new GraphicsPresetEntry<bool>(CVars.LightBlur, true, true, true, true),
        new GraphicsPresetEntry<bool>(CCVars.AmbientOcclusion, false, true, true, true),
        new GraphicsPresetEntry<float>(CCVars.AmbientOcclusionResolutionScale, 0.25f, 0.25f, 0.5f, 1f),
        new GraphicsPresetEntry<bool>(CCVars.ParallaxLowQuality, true, false, false, false),
        new GraphicsPresetEntry<int>(GoobCVars.ParticleQuality, 1, 2, 3, 4),
        new GraphicsPresetEntry<bool>(GoobCVars.SoftLight, false, true, true, true),
        new GraphicsPresetEntry<bool>(GoobCVars.Bloom, false, true, true, true),
        new GraphicsPresetEntry<bool>(GoobCVars.BounceLight, false, false, true, true),
        new GraphicsPresetEntry<bool>(GoobCVars.BounceLightDetail, false, false, true, true),
        new GraphicsPresetEntry<int>(GoobCVars.BounceLightRays, 4, 6, 8, 12),
        new GraphicsPresetEntry<float>(GoobCVars.BounceLightResolution, 0.25f, 0.25f, 0.5f, 0.5f),
        new GraphicsPresetEntry<bool>(GoobCVars.DustMotes, false, false, true, true),
        new GraphicsPresetEntry<bool>(GoobCVars.AreaTints, false, true, true, true),
        new GraphicsPresetEntry<bool>(GoobCVars.Vignette, false, true, true, true),
        new GraphicsPresetEntry<bool>(GoobCVars.FilmGrain, false, false, true, true),
    };

    private ISawmill _sawmill = default!;

    private bool _applying;
    private bool _optionsChanged;

    private EntityUid? _lastPlayer;
    private TimeSpan _measureFrom;
    private float _windowTime;
    private int _windowFrames;
    private int _slowWindows;

    private GraphicsPresetLevel? _levelBeforeStep;
    private float _fpsBeforeStep;
    private bool _stopped;

    private GraphicsPresetLevel Preset => (GraphicsPresetLevel) _cfg.GetCVar(GoobCVars.GraphicsPreset);

    private GraphicsPresetLevel Level => Preset == GraphicsPresetLevel.Auto
        ? (GraphicsPresetLevel) _cfg.GetCVar(GoobCVars.GraphicsAutoLevel)
        : Preset;

    public void Initialize()
    {
        _sawmill = _log.GetSawmill("graphics.preset");

        if (!_cfg.GetCVar(GoobCVars.GraphicsPresetChosen))
            ChooseFirstPreset();
        else if (Level != GraphicsPresetLevel.Custom)
            Apply(Level);

        foreach (var entry in Entries)
        {
            entry.Subscribe(_cfg, OnOptionChanged);
        }

        _cfg.OnValueChanged(GoobCVars.GraphicsPreset, OnPresetChanged);
    }

    public void FrameUpdate(float frameTime)
    {
        if (_optionsChanged)
        {
            _optionsChanged = false;
            CheckCustom();
        }

        Measure(frameTime);
    }

    private void ChooseFirstPreset()
    {
        _cfg.SetCVar(GoobCVars.GraphicsPresetChosen, true);

        foreach (var entry in Entries)
        {
            if (entry.IsDefault(_cfg))
                continue;

            _cfg.SetCVar(GoobCVars.BounceLight, false);
            _cfg.SetCVar(GoobCVars.GraphicsPreset, (int) GraphicsPresetLevel.Custom);
            _cfg.SaveToFile();
            return;
        }

        StartAuto();
    }

    private void OnPresetChanged(int value)
    {
        switch ((GraphicsPresetLevel) value)
        {
            case GraphicsPresetLevel.Custom:
                break;
            case GraphicsPresetLevel.Auto:
                StartAuto();
                break;
            default:
                Apply((GraphicsPresetLevel) value);
                break;
        }
    }

    private void OnOptionChanged()
    {
        if (!_applying)
            _optionsChanged = true;
    }

    private void CheckCustom()
    {
        var level = Level;
        if (level == GraphicsPresetLevel.Custom)
            return;

        foreach (var entry in Entries)
        {
            if (entry.Matches(_cfg, level))
                continue;

            _cfg.SetCVar(GoobCVars.GraphicsPreset, (int) GraphicsPresetLevel.Custom);
            _cfg.SaveToFile();
            return;
        }
    }

    private void StartAuto()
    {
        _stopped = false;
        _levelBeforeStep = null;

        var level = Environment.ProcessorCount switch
        {
            <= 2 => GraphicsPresetLevel.Low,
            <= 4 => GraphicsPresetLevel.Medium,
            _ => GraphicsPresetLevel.High,
        };

        ApplyAuto(level, WarmupTime);
    }

    private void ApplyAuto(GraphicsPresetLevel level, TimeSpan delay)
    {
        Apply(level);
        _cfg.SetCVar(GoobCVars.GraphicsAutoLevel, (int) level);
        _cfg.SaveToFile();
        RestartMeasuring(delay);
    }

    private void Apply(GraphicsPresetLevel level)
    {
        _applying = true;
        try
        {
            foreach (var entry in Entries)
            {
                entry.Apply(_cfg, level);
            }
        }
        finally
        {
            _applying = false;
        }
    }

    private void Measure(float frameTime)
    {
        if (_stopped || Preset != GraphicsPresetLevel.Auto || _client.RunLevel != ClientRunLevel.InGame)
            return;

        var player = _player.LocalEntity;
        if (player != _lastPlayer)
        {
            _lastPlayer = player;
            _levelBeforeStep = null;
            RestartMeasuring(WarmupTime);
        }

        if (player == null || !_clyde.IsFocused)
        {
            ResetWindow();
            return;
        }

        if (_timing.RealTime < _measureFrom || frameTime > MaxFrameSeconds)
            return;

        _windowTime += frameTime;
        _windowFrames++;

        if (_windowTime < WindowSeconds)
            return;

        var fps = _windowFrames / _windowTime;
        ResetWindow();
        OnMeasured(fps);
    }

    private void OnMeasured(float fps)
    {
        var level = Level;

        if (_levelBeforeStep is { } previous)
        {
            _levelBeforeStep = null;

            if (fps < _fpsBeforeStep * (1f + MinStepGain))
            {
                _sawmill.Info($"Lowering to {level} only went from {_fpsBeforeStep:0} to {fps:0} FPS, going back to {previous}.");
                _stopped = true;
                ApplyAuto(previous, WarmupTime);
                return;
            }
        }

        if (fps >= _cfg.GetCVar(GoobCVars.GraphicsAutoMinFps))
        {
            _slowWindows = 0;
            return;
        }

        if (++_slowWindows < SlowWindowsToStep || level <= GraphicsPresetLevel.Low)
            return;

        _sawmill.Info($"Averaging {fps:0} FPS, lowering graphics from {level}.");
        _levelBeforeStep = level;
        _fpsBeforeStep = fps;
        ApplyAuto(level - 1, SettleTime);
    }

    private void RestartMeasuring(TimeSpan delay)
    {
        _measureFrom = _timing.RealTime + delay;
        _slowWindows = 0;
        ResetWindow();
    }

    private void ResetWindow()
    {
        _windowTime = 0f;
        _windowFrames = 0;
    }
}
