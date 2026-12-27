using Content.Goobstation.Shared.Washing;
using Content.Shared.Storage;
using Robust.Client.GameObjects;

namespace Content.Goobstation.Client.Washing;

public sealed partial class WashingMachineVisualsSystem : VisualizerSystem<WashingMachineComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, WashingMachineComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        AppearanceSystem.TryGetData<bool>(uid, StorageVisuals.Open, out var open, args.Component);
        AppearanceSystem.TryGetData<bool>(uid, StorageVisuals.HasContents, out var full, args.Component);
        AppearanceSystem.TryGetData<bool>(uid, WashingMachineVisuals.Running, out var running, args.Component);
        AppearanceSystem.TryGetData<bool>(uid, WashingMachineVisuals.Bloody, out var bloody, args.Component);

        var state = running
            ? $"wm_running_{(bloody ? 1 : 0)}"
            : $"wm_{(open ? 1 : 0)}_{(bloody ? "blood" : full ? "1" : "0")}";

        SpriteSystem.LayerSetRsiState((uid, args.Sprite), WashingMachineVisualLayers.Base, state);
    }
}
