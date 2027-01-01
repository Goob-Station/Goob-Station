using Content.Goobstation.Common.Movement;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Maps;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.Movement.Systems;

public abstract partial class SharedMoverController
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly ItemToggleSystem _toggle = default!;

    private static readonly ProtoId<SoundCollectionPrototype> DefaultBarestep = "BarestepHard";
    private static readonly string[] FootstepLayerSlots = { "shoes", "outerClothing" };

    private SoundSpecifier? GetTileStepSound(ContentTileDefinition tile, bool haveShoes)
    {
        if (haveShoes)
            return tile.FootstepSounds;

        if (tile.BarestepSounds is SoundCollectionSpecifier bare
            && bare.Collection == DefaultBarestep
            && tile.FootstepSounds is SoundCollectionSpecifier { Collection: { } surface }
            && _proto.TryIndex<BarestepSoundPrototype>(surface.Id, out var barestep))
            return barestep.Sound;

        return tile.BarestepSounds;
    }

    private void PlayFootstepLayers(EntityUid uid, EntityUid user, AudioParams step)
    {
        foreach (var slot in FootstepLayerSlots)
        {
            if (!_inventory.TryGetSlotEntity(uid, slot, out var item)
                || !TryComp(item, out FootstepLayerComponent? layer)
                || layer.RequireActive && !_toggle.IsActivated(item.Value))
                continue;

            var layerParams = layer.Sound.Params;
            _audio.PlayPredicted(layer.Sound,
                uid,
                user,
                layerParams
                    .WithVolume(layerParams.Volume + step.Volume)
                    .WithVariation(layerParams.Variation ?? step.Variation));
        }
    }
}
