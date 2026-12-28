// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.CCVar;
using Content.Shared.Eui;
using Robust.Shared.Configuration;
using Robust.Shared.Serialization;

namespace Content.Shared.Light;

[Serializable, NetSerializable]
public enum SunlightSetting : byte
{
    Speed,
    Calculate,
    Render,
    Prediction,
    Glass,
    RenderScale,
    Temporal,
    Frames,
    Delay,
    Fade,
    Blur,
    Ambient,
    Atmosphere,
}

/// <summary>
/// Shares a setting's display and validation limits between the client and server.
/// </summary>
public readonly record struct SunlightOption(SunlightSetting Setting, CVarDef CVar, string Label,
    float Min = 0f, float Max = 1f, int Decimals = 0);

public static class StationSunlightSettings
{
    public static readonly IReadOnlyList<SunlightOption> Options = new SunlightOption[]
    {
        new(SunlightSetting.Speed, CCVars.SunAngularSpeed, "station-sunlight-speed", -60f, 60f, 2),
        new(SunlightSetting.Calculate, CCVars.StationSunlight, "station-sunlight-calculate"),
        new(SunlightSetting.Render, CCVars.StationSunlightRender, "station-sunlight-render"),
        new(SunlightSetting.Prediction, CCVars.StationSunlightPrediction, "station-sunlight-prediction"),
        new(SunlightSetting.Glass, CCVars.StationSunlightGlass, "station-sunlight-glass"),
        new(SunlightSetting.RenderScale, CCVars.StationSunlightRenderScale, "station-sunlight-scale", 0.25f, 2f, 2),
        new(SunlightSetting.Temporal, CCVars.StationSunlightTemporal, "station-sunlight-temporal"),
        new(SunlightSetting.Frames, CCVars.StationSunlightFrames, "station-sunlight-frames", 1, 4),
        new(SunlightSetting.Delay, CCVars.StationSunlightDelayMs, "station-sunlight-delay", 0, 750),
        new(SunlightSetting.Fade, CCVars.StationSunlightFadeMs, "station-sunlight-fade", -1, 250),
        new(SunlightSetting.Blur, CCVars.StationSunlightBlurRadius, "station-sunlight-blur", 0, 3, 2),
        // Keep option IDs aligned with server lookup so clients can only edit the allowlisted CVars.
        new(SunlightSetting.Ambient, CCVars.StationSunlightAmbient, "station-sunlight-ambient", -1, 1, 2),
        new(SunlightSetting.Atmosphere, CCVars.StationSunlightAtmosphere, "station-sunlight-atmosphere", 0, 1, 2),
    };

    /// <summary>
    /// Resolves an ambient brightness override. Unset or invalid values use the authored map color.
    /// </summary>
    public static Color ResolveAmbient(Color authored, float brightness)
    {
        if (!float.IsFinite(brightness) || brightness < 0f)
            return authored;

        var level = Math.Min(brightness, 1f);
        return new Color(level, level, level, authored.A);
    }

    /// <summary>
    /// Resolves the haze color and clamps opacity for values entered through the console or the admin window.
    /// </summary>
    public static Color ResolveSky(string tint, float atmosphere) =>
        Color.FromHex(tint, Color.FromHex(CCVars.StationSunlightSkyColor.DefaultValue))
            .WithAlpha(float.IsFinite(atmosphere) ? Math.Clamp(atmosphere, 0f, 1f) : 0f);
}

[Serializable, NetSerializable]
public readonly record struct SunlightSettingValue(SunlightSetting Setting, float Value);

[Serializable, NetSerializable]
public sealed class StationSunlightSettingsState(SunlightSettingValue[] values, Color color, Color skyColor) : EuiStateBase
{
    public readonly SunlightSettingValue[] Values = values;
    public readonly Color Color = color;
    public readonly Color SkyColor = skyColor;
}

[Serializable, NetSerializable]
public sealed class StationSunlightSettingsChange(SunlightSettingValue[] values, Color? color, Color? skyColor) : EuiMessageBase
{
    public readonly SunlightSettingValue[] Values = values;
    public readonly Color? Color = color;
    public readonly Color? SkyColor = skyColor;
}
