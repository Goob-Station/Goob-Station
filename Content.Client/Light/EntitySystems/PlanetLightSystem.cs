// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Shared.CCVar;
using Content.Shared.Light;
using Content.Shared.Light.Components;
using Robust.Client;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client.Light.EntitySystems;

public sealed class PlanetLightSystem : EntitySystem
{
    // Expire snapshots after a stalled connection so obsolete lighting cannot stay attached to the scene.
    private static readonly TimeSpan SunlightTimeout = TimeSpan.FromSeconds(3);
    internal const int MaxBlendSamples = 4;
    private const int MaxSunlightSamples = 16;

    [Dependency] private readonly IConfigurationManager _cfgManager = default!;
    [Dependency] private readonly IOverlayManager _overlayMan = default!;
    [Dependency] private readonly IBaseClient _client = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private StationSunlightEvent? _stationSunlight;
    private StationSunlightOverlay? _sunlightOverlay;
    private readonly List<SunlightSample> _sunlightSamples = new(MaxSunlightSamples);
    private TimeSpan _sunlightExpires;
    private bool _temporalSunlight;
    private int _sunlightFrames;

    // Route readback through the active renderer so a disabled pass cannot allocate lab textures.
    internal void CaptureLabMask(string name, Robust.Shared.ContentPack.IWritableDirProvider data)
    {
        _sunlightOverlay?.CaptureLabMask(name, data);
    }

    // Use the shared simulation clock so the same star angle can drive live shadows and panel indicators.
    internal bool PredictSunlight => _cfgManager.GetCVar(CCVars.StationSunlightPrediction);
    internal Color SunlightColor { get; private set; }

    internal Vector2 GetSunlightProjectionDirection(StationSunlightEvent latest)
    {
        return PredictSunlight
            ? SunlightProjectionGeometry.PredictDirection(latest.Direction, latest.AngularVelocity,
                _timing.CurTime - latest.SampleTime)
            : latest.Direction;
    }

    // Bound console-provided mask settings to keep sampling predictable on every client.
    internal float SunlightBlurRadius
    {
        get
        {
            var radius = _cfgManager.GetCVar(CCVars.StationSunlightBlurRadius);
            return float.IsFinite(radius) ? Math.Clamp(radius, 0f, 3f) : 0.5f;
        }
    }

    internal float SunlightRenderScale
    {
        get
        {
            var scale = _cfgManager.GetCVar(CCVars.StationSunlightRenderScale);
            return float.IsFinite(scale) ? Math.Clamp(scale, 0.25f, 2f) : 1f;
        }
    }

    /// <summary>
    /// Enables / disables the ambient occlusion overlay.
    /// </summary>
    public bool AmbientOcclusion
    {
        get => _ambientOcclusion;
        set
        {
            if (_ambientOcclusion == value)
                return;

            _ambientOcclusion = value;

            if (value)
            {
                _overlayMan.AddOverlay(new AmbientOcclusionOverlay());
            }
            else
            {
                _overlayMan.RemoveOverlay<AmbientOcclusionOverlay>();
            }
        }
    }

    private bool _ambientOcclusion;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GetClearColorEvent>(OnClearColor);
        // Keep directional snapshots independent of the ordinary map lighting state.
        SubscribeNetworkEvent<StationSunlightEvent>(OnStationSunlight);
        _client.RunLevelChanged += OnRunLevelChanged;

        _cfgManager.OnValueChanged(CCVars.AmbientOcclusion, val =>
        {
            AmbientOcclusion = val;
        }, true);

        _overlayMan.AddOverlay(new BeforeLightTargetOverlay());
        _overlayMan.AddOverlay(new RoofOverlay(EntityManager));
        _overlayMan.AddOverlay(new TileEmissionOverlay(EntityManager));
        _overlayMan.AddOverlay(new LightBlurOverlay());
        _overlayMan.AddOverlay(new SunShadowOverlay());
        _overlayMan.AddOverlay(new AfterLightTargetOverlay());
        // Apply replicated toggles immediately and dispose their subscriptions with the entity system.
        Subs.CVar(_cfgManager, CCVars.StationSunlightRender, SetSunlightRender, true);
        Subs.CVar(_cfgManager, CCVars.StationSunlightTemporal, SetSunlightTemporal, true);
        Subs.CVar(_cfgManager, CCVars.StationSunlightFrames, SetSunlightFrames, true);
        Subs.CVar(_cfgManager, CCVars.StationSunlightColor, value => SunlightColor =
            Color.FromHex(value, Color.FromHex(CCVars.StationSunlightColor.DefaultValue)).WithAlpha(0.8f), true);
    }

    private void OnStationSunlight(StationSunlightEvent ev)
    {
        // Use arrival time for the interpolation buffer, which must remain stable when simulation ticks pause or catch up.
        var now = _timing.RealTime;
        if (ev.Regions.Length == 0 || now >= _sunlightExpires)
            _sunlightSamples.Clear();

        _stationSunlight = ev;
        _sunlightExpires = now + SunlightTimeout;

        if (!_temporalSunlight || _sunlightOverlay == null || ev.Regions.Length == 0)
            return;

        var sample = new SunlightSample(ev, now);
        if (_sunlightSamples.Count > 0 && _sunlightSamples[^1].Time == now)
        {
            _sunlightSamples[^1] = sample;
            return;
        }

        if (_sunlightSamples.Count == MaxSunlightSamples)
            _sunlightSamples.RemoveAt(0);

        _sunlightSamples.Add(sample);
    }

    // Clear history between sessions so a recycled viewport cannot show the previous round.
    private void OnRunLevelChanged(object? sender, RunLevelChangedEventArgs ev)
    {
        if (ev.NewLevel != ClientRunLevel.InGame)
        {
            _stationSunlight = null;
            _sunlightSamples.Clear();
            _sunlightOverlay?.ClearMasks();
        }
    }

    internal StationSunlightEvent? GetStationSunlight()
    {
        return _timing.RealTime < _sunlightExpires ? _stationSunlight : null;
    }

    internal int GetSunlightBlend(StationSunlightEvent latest, Span<SunlightBlendSample> result)
    {
        if (_sunlightFrames <= 1 || _sunlightSamples.Count <= 1)
        {
            result[0] = new SunlightBlendSample(latest, 1f);
            return 1;
        }

        // Render slightly behind receipt time so there are usually two snapshots to interpolate.
        var delay = Math.Clamp(_cfgManager.GetCVar(CCVars.StationSunlightDelayMs), 0, 750);
        var fade = _cfgManager.GetCVar(CCVars.StationSunlightFadeMs);
        var displayTime = _timing.RealTime - TimeSpan.FromMilliseconds(delay);
        return BlendSunlightSamples(_sunlightSamples, displayTime, _sunlightFrames, fade, result);
    }

    internal static int BlendSunlightSamples(IReadOnlyList<SunlightSample> samples, TimeSpan displayTime,
        int frames, int fadeMs, Span<SunlightBlendSample> result)
    {
        var next = 1;
        while (next < samples.Count && samples[next].Time <= displayTime)
            next++;

        var earlier = next - 1;
        var last = earlier;
        var transition = 0f;
        if (next < samples.Count && fadeMs != 0)
        {
            var gap = samples[next].Time - samples[earlier].Time;
            var duration = fadeMs < 0 ? gap : TimeSpan.FromMilliseconds(Math.Min(fadeMs, gap.TotalMilliseconds));
            var remaining = samples[next].Time - displayTime;
            if (remaining < duration)
            {
                last = next;
                transition = (float) (1.0 - remaining / duration);
            }
        }

        // Interpolate two rolling averages. Adjacent windows share all but their outer samples;
        // reserving one slot for the incoming snapshot keeps the total number of taps within the setting.
        var earlierCount = Math.Min(frames - 1, earlier + 1);
        var lastCount = Math.Min(frames - 1, last + 1);
        var first = earlier - earlierCount + 1;
        var firstLast = last - lastCount + 1;
        for (var i = last; i >= first; i--)
        {
            var weight = (i <= earlier ? (1f - transition) / earlierCount : 0f)
                       + (i >= firstLast ? transition / lastCount : 0f);
            result[last - i] = new SunlightBlendSample(samples[i].Snapshot, weight);
        }

        return last - first + 1;
    }

    // Release render targets on a live disable so the showcase can compare cost with the pass removed.
    private void SetSunlightRender(bool enabled)
    {
        _sunlightSamples.Clear();
        if (enabled && _sunlightOverlay == null)
        {
            _sunlightOverlay = new StationSunlightOverlay(this, EntityManager);
            _overlayMan.AddOverlay(_sunlightOverlay);
        }
        else if (!enabled && _sunlightOverlay is { } overlay)
        {
            _overlayMan.RemoveOverlay(overlay);
            overlay.Dispose();
            _sunlightOverlay = null;
        }
    }

    // Reset masks when filtering changes so an old blend cannot leak across a toggle.
    private void SetSunlightTemporal(bool enabled)
    {
        _temporalSunlight = enabled;
        _sunlightSamples.Clear();
        _sunlightOverlay?.ClearMasks();
    }

    private void SetSunlightFrames(int frames)
    {
        _sunlightFrames = Math.Clamp(frames, 1, MaxBlendSamples);
        _sunlightOverlay?.ClearMasks();
    }

    // Preserve authored ambient values for unrelated maps such as salvage and away missions.
    internal Color GetSunlightAmbient(EntityUid map, Color authored) =>
        HasComp<StationSunlightEnvironmentComponent>(map)
            ? StationSunlightSettings.ResolveAmbient(authored, _cfgManager.GetCVar(CCVars.StationSunlightAmbient))
            : authored;

    private void OnClearColor(ref GetClearColorEvent ev)
    {
        ev.Color = Color.Transparent;
    }

    public override void Shutdown()
    {
        SetSunlightRender(false);
        base.Shutdown();
        _client.RunLevelChanged -= OnRunLevelChanged;
        _overlayMan.RemoveOverlay<BeforeLightTargetOverlay>();
        _overlayMan.RemoveOverlay<RoofOverlay>();
        _overlayMan.RemoveOverlay<TileEmissionOverlay>();
        _overlayMan.RemoveOverlay<LightBlurOverlay>();
        _overlayMan.RemoveOverlay<SunShadowOverlay>();
        _overlayMan.RemoveOverlay<AfterLightTargetOverlay>();
    }

    // Keep the arrival timestamp separate from the server sample time used for angle prediction.
    internal readonly record struct SunlightSample(StationSunlightEvent Snapshot, TimeSpan Time);
    internal readonly record struct SunlightBlendSample(StationSunlightEvent Snapshot, float Weight);
}
