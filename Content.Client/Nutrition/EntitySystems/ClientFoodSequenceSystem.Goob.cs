using Content.Shared.Nutrition.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.Nutrition.EntitySystems;

public sealed partial class ClientFoodSequenceSystem
{
    private void AddEntityLayers(Entity<FoodSequenceStartPointComponent> start,
        SpriteComponent sprite,
        EntProtoId entProto,
        FoodSequenceVisualLayer state,
        int counter)
    {
        if (!ProtoMan.TryIndex(entProto, out var proto)
            || !proto.TryGetComponent<SpriteComponent>(out var protoSprite, EntityManager.ComponentFactory))
            return;

        Entity<SpriteComponent?> ent = (start.Owner, sprite);
        var position = start.Comp.StartPosition + start.Comp.Offset * counter + state.LocalOffset;
        var layerCount = 0;
        foreach (var layer in protoSprite.AllLayers)
        {
            if (!layer.Visible || layer.ActualRsi is not { } rsi || layer.RsiState.Name is not { } stateName)
                continue;

            var key = $"food-layer-{counter}-{layerCount++}";
            start.Comp.RevealedLayers.Add(key);

            _sprite.LayerMapTryGet(ent, start.Comp.TargetLayerMap, out var index, false);
            if (start.Comp.InverseLayers)
                index++;

            _sprite.AddBlankLayer((start.Owner, sprite), index);
            _sprite.LayerMapSet(ent, key, index);
            _sprite.LayerSetSprite(ent, index, new SpriteSpecifier.Rsi(rsi.Path, stateName));
            _sprite.LayerSetColor(ent, index, layer.Color);
            _sprite.LayerSetScale(ent, index, state.Scale);
            _sprite.LayerSetOffset(ent, index, position);
        }
    }
}
