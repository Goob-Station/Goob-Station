using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Common.Graphics;

namespace Content.Client.Options.UI.Tabs;

public sealed partial class GraphicsTab
{
    private const float MaxBloom = 1.5f;
    private const float MaxFilmGrain = 0.2f;

    private void AddGoobOptions()
    {
        Control.AddOptionCheckBox(GoobCVars.SoftLight, SoftLightCheckBox);
        Control.AddOptionCheckBox(GoobCVars.BounceLight, BounceLightCheckBox);
        Control.AddOptionCheckBox(GoobCVars.Bloom, BloomCheckBox);
        Control.AddOptionPercentSlider(GoobCVars.BloomStrength, BloomStrengthSlider, max: MaxBloom);
        Control.AddOptionCheckBox(GoobCVars.DustMotes, DustMotesCheckBox);
        Control.AddOptionCheckBox(GoobCVars.AreaTints, AreaTintsCheckBox);
        Control.AddOptionCheckBox(GoobCVars.Vignette, VignetteCheckBox);
        Control.AddOptionPercentSlider(GoobCVars.VignetteStrength, VignetteStrengthSlider);
        Control.AddOptionCheckBox(GoobCVars.FilmGrain, FilmGrainCheckBox);
        Control.AddOptionPercentSlider(GoobCVars.FilmGrainStrength, FilmGrainStrengthSlider, max: MaxFilmGrain);
        Control.AddOptionCheckBox(GoobCVars.HitColorSplit, HitColorSplitCheckBox);
        Control.AddOptionCheckBox(GoobCVars.RadiationGrain, RadiationGrainCheckBox);

        Control.AddOptionDropDown(GoobCVars.GraphicsPreset,
            DropDownGraphicsPreset,
            [
                new OptionDropDownCVar<int>.ValueOption((int) GraphicsPresetLevel.Auto, Loc.GetString("ui-options-graphics-preset-auto")),
                new OptionDropDownCVar<int>.ValueOption((int) GraphicsPresetLevel.Low, Loc.GetString("ui-options-graphics-preset-low")),
                new OptionDropDownCVar<int>.ValueOption((int) GraphicsPresetLevel.Medium, Loc.GetString("ui-options-graphics-preset-medium")),
                new OptionDropDownCVar<int>.ValueOption((int) GraphicsPresetLevel.High, Loc.GetString("ui-options-graphics-preset-high")),
                new OptionDropDownCVar<int>.ValueOption((int) GraphicsPresetLevel.Ultra, Loc.GetString("ui-options-graphics-preset-ultra")),
                new OptionDropDownCVar<int>.ValueOption((int) GraphicsPresetLevel.Custom, Loc.GetString("ui-options-graphics-preset-custom")),
            ]);

        _cfg.OnValueChanged(GoobCVars.GraphicsPreset, _ => Control.ReloadValues());
        _cfg.OnValueChanged(GoobCVars.GraphicsAutoLevel, _ => Control.ReloadValues());
    }
}
