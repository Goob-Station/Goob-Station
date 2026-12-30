using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>Opt in to local sunlight lab captures: 0 off, 1 frames, 2 frames and masks.</summary>
    public static readonly CVarDef<int> StationSunlightLabCapture =
        CVarDef.Create("light.station_sunlight_lab_capture", 0, CVar.CLIENTONLY);

    // Let the host pause directional snapshots while preserving the rest of map lighting.
    public static readonly CVarDef<bool> StationSunlight =
        CVarDef.Create("light.station_sunlight", true, CVar.SERVERONLY | CVar.ARCHIVE);

    /// <summary>Draws directional station sunlight on clients. The server still computes the snapshots.</summary>
    public static readonly CVarDef<bool> StationSunlightRender =
        CVarDef.Create("light.station_sunlight_render", true, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>Projects nearby moving grid contours using the client's interpolated poses.</summary>
    public static readonly CVarDef<bool> StationSunlightPrediction =
        CVarDef.Create("light.station_sunlight_prediction", true, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>Glass filters, attenuates and diffuses transmitted sunlight.</summary>
    public static readonly CVarDef<bool> StationSunlightGlass =
        CVarDef.Create("light.station_sunlight_glass", true, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>Base direct sunlight color as an sRGB hex color.</summary>
    public static readonly CVarDef<string> StationSunlightColor =
        CVarDef.Create("light.station_sunlight_color", "#FFDC82", CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>Interpolates between directional sunlight snapshots on clients.</summary>
    public static readonly CVarDef<bool> StationSunlightTemporal =
        CVarDef.Create("light.station_sunlight_temporal", true, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>Maximum number of sunlight snapshots in the temporal blend, from 1 to 4.</summary>
    public static readonly CVarDef<int> StationSunlightFrames =
        CVarDef.Create("light.station_sunlight_frames", 2, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>Client interpolation buffer in milliseconds, from 0 to 750.</summary>
    public static readonly CVarDef<int> StationSunlightDelayMs =
        CVarDef.Create("light.station_sunlight_delay_ms", 220, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>Cross-fade time in milliseconds. -1 uses the entire snapshot interval and 0 switches instantly.</summary>
    public static readonly CVarDef<int> StationSunlightFadeMs =
        CVarDef.Create("light.station_sunlight_fade_ms", -1, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>Spatial filter radius in sunlight mask pixels, from 0 to 3.</summary>
    public static readonly CVarDef<float> StationSunlightBlurRadius =
        CVarDef.Create("light.station_sunlight_blur_radius", 0.5f, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>Sunlight mask resolution relative to the client light target, clamped to 0.25–2.</summary>
    public static readonly CVarDef<float> StationSunlightRenderScale =
        CVarDef.Create("light.station_sunlight_render_scale", 1f, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>
    /// Allow zero speed so a showcase can hold the current angle while comparing render settings.
    /// </summary>
    public static readonly CVarDef<float> SunAngularSpeed =
        CVarDef.Create("light.sun_angular_speed", 0.1f, CVar.SERVERONLY | CVar.ARCHIVE);

    // Use -1 to keep the map author's ambient color until a showcase override is selected.
    public static readonly CVarDef<float> StationSunlightAmbient =
        CVarDef.Create("light.station_sunlight_ambient", -1f, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    // Keep the sky controls independent of the direct light so the atmosphere can be previewed by itself.
    public static readonly CVarDef<float> StationSunlightAtmosphere =
        CVarDef.Create("light.station_sunlight_atmosphere", 0f, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    public static readonly CVarDef<string> StationSunlightSkyColor =
        CVarDef.Create("light.station_sunlight_sky_color", "#6084B8", CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    public static readonly CVarDef<bool> AmbientOcclusion =
        CVarDef.Create("light.ambient_occlusion", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Distance in world-pixels of ambient occlusion.
    /// </summary>
    public static readonly CVarDef<string> AmbientOcclusionColor =
        CVarDef.Create("light.ambient_occlusion_color", "#04080FAA", CVar.CLIENTONLY);

    /// <summary>
    /// Distance in world-pixels of ambient occlusion.
    /// </summary>
    public static readonly CVarDef<float> AmbientOcclusionDistance =
        CVarDef.Create("light.ambient_occlusion_distance", 4f, CVar.CLIENTONLY);
}
