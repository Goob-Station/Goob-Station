using Content.Goobstation.Shared.Medical.PatientCare;
using Robust.Client.GameObjects;

namespace Content.Goobstation.Client.Medical;

public sealed partial class IVDripVisualizerSystem : VisualizerSystem<IVDripComponent>
{
    private const int FillLevels = 6;

    protected override void OnAppearanceChange(EntityUid uid, IVDripComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite is not { } sprite || !SpriteSystem.LayerMapTryGet((uid, sprite), IVDripVisuals.Fill, out var layer, false))
            return;

        AppearanceSystem.TryGetData<float>(uid, IVDripVisuals.Fill, out var fraction, args.Component);
        var level = (int) MathF.Ceiling(Math.Clamp(fraction, 0f, 1f) * FillLevels);
        SpriteSystem.LayerSetVisible((uid, sprite), layer, level > 0);
        if (level == 0)
            return;

        SpriteSystem.LayerSetRsiState((uid, sprite), layer, $"fill{level}");
        if (AppearanceSystem.TryGetData<Color>(uid, IVDripVisuals.Color, out var color, args.Component))
            SpriteSystem.LayerSetColor((uid, sprite), layer, color);
    }
}
