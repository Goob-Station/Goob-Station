using Content.Goobstation.Common.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;

namespace Content.Goobstation.Client.Rendering;

public sealed partial class RenderingSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IOverlayManager _overlay = default!;

    public float Bloom => _bloom ? _bloomStrength : 0f;
    public float Vignette => _vignette ? _vignetteStrength : 0f;
    public float FilmGrain => _grain ? _grainStrength : 0f;

    public bool BounceLight { get; private set; }
    public bool BounceDetail { get; private set; }
    public int BounceRays { get; private set; }
    public float BounceResolution { get; private set; }
    public bool DustMotes { get; private set; }

    private bool _bloom;
    private float _bloomStrength;
    private bool _vignette;
    private float _vignetteStrength;
    private bool _grain;
    private float _grainStrength;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, GoobCVars.Bloom, value => _bloom = value, true);
        Subs.CVar(_cfg, GoobCVars.BloomStrength, value => _bloomStrength = Math.Clamp(value, 0f, 3f), true);
        Subs.CVar(_cfg, GoobCVars.Vignette, value => _vignette = value, true);
        Subs.CVar(_cfg, GoobCVars.VignetteStrength, value => _vignetteStrength = Math.Clamp(value, 0f, 1f), true);
        Subs.CVar(_cfg, GoobCVars.FilmGrain, value => _grain = value, true);
        Subs.CVar(_cfg, GoobCVars.FilmGrainStrength, value => _grainStrength = Math.Clamp(value, 0f, 1f), true);
        Subs.CVar(_cfg, GoobCVars.DustMotes, value => DustMotes = value, true);
        Subs.CVar(_cfg, GoobCVars.BounceLightDetail, value => BounceDetail = value, true);
        Subs.CVar(_cfg, GoobCVars.BounceLightRays, value => BounceRays = Math.Clamp(value, 4, 32), true);
        Subs.CVar(_cfg, GoobCVars.BounceLightResolution, value => BounceResolution = Math.Clamp(value, 0.25f, 1f), true);

        _overlay.AddOverlay(new PostProcessOverlay(this));
        Subs.CVar(_cfg, GoobCVars.SoftLight, OnSoftLightChanged, true);
        Subs.CVar(_cfg, GoobCVars.BounceLight, OnBounceLightChanged, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<PostProcessOverlay>();
        _overlay.RemoveOverlay<SoftLightOverlay>();
        _overlay.RemoveOverlay<BounceLightOverlay>();
    }

    private void OnSoftLightChanged(bool enabled)
    {
        if (!enabled)
            _overlay.RemoveOverlay<SoftLightOverlay>();
        else if (!_overlay.HasOverlay<SoftLightOverlay>())
            _overlay.AddOverlay(new SoftLightOverlay());
    }

    private void OnBounceLightChanged(bool enabled)
    {
        BounceLight = enabled;

        if (!enabled)
            _overlay.RemoveOverlay<BounceLightOverlay>();
        else if (!_overlay.HasOverlay<BounceLightOverlay>())
            _overlay.AddOverlay(new BounceLightOverlay(this));
    }
}
