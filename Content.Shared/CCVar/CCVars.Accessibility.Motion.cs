using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    // CVars in this file should exist to make visual effects less harmful for players with motion sensitivity or photosensitivity.
    // These CVars are deliberately modular to allow users more agency over their experience in game.
    // Please do not use CVars as a bandaid for effects that could otherwise be made accessible without issue.

    /// <summary>
    ///     Decreases the intensity of the vacuum overlay 1.0f is maximum.
    /// </summary>
    public static readonly CVarDef<float> VacuumOverlayIntensity =
        CVarDef.Create("accessibility.vacuum_overlay_intensity", 0.5f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    ///     Toggles vacuum overlay serverside. If you do not want it as an option for your players use this.
    /// </summary>
    public static readonly CVarDef<bool> VacuumOverlay =
        CVarDef.Create("accessibility.vacuum_overlay", true, CVar.ARCHIVE | CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    ///     Decreases motion on the heat distortion shader.
    /// </summary>
    public static readonly CVarDef<bool> DisableHeatDistortion =
        CVarDef.Create("accessibility.disable_heat_distortion", false, CVar.CLIENTONLY | CVar.ARCHIVE);
}
