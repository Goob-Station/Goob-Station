using System.Numerics;
using Content.Goobstation.Shared.Visuals;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Utility;

namespace Content.Goobstation.Client.Visuals;

public sealed partial class DisplayContainedSpriteSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<DisplayContainedSpriteComponent> ent, ref ComponentStartup args)
    {
        Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnInserted(Entity<DisplayContainedSpriteComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.Container)
            Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<DisplayContainedSpriteComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.Container)
            Refresh(ent);
    }

    private void Refresh(Entity<DisplayContainedSpriteComponent> ent)
    {
        if (!_spriteQuery.TryComp(ent, out var sprite))
            return;

        Entity<SpriteComponent?> target = (ent, sprite);
        foreach (var key in ent.Comp.Layers)
        {
            _sprite.RemoveLayer(target, key, false);
        }

        ent.Comp.Layers.Clear();

        if (!_container.TryGetContainer(ent, ent.Comp.Container, out var container))
            return;

        foreach (var contained in container.ContainedEntities)
        {
            if (!_spriteQuery.TryComp(contained, out var source))
                continue;

            foreach (var layer in source.AllLayers)
            {
                if (!layer.Visible || layer.ActualRsi is not { } rsi || layer.RsiState.Name is not { } state)
                    continue;

                var key = $"contained-sprite-{ent.Comp.Layers.Count}";
                var index = _sprite.AddLayer(target, new SpriteSpecifier.Rsi(rsi.Path, state));
                _sprite.LayerMapSet(target, key, index);
                _sprite.LayerSetColor(target, index, layer.Color * source.Color);
                _sprite.LayerSetScale(target, index, layer.Scale * ent.Comp.Scale);
                var offset = layer is SpriteComponent.Layer concrete ? concrete.Offset : Vector2.Zero;
                _sprite.LayerSetOffset(target, index, offset + ent.Comp.Offset);
                ent.Comp.Layers.Add(key);
            }
        }
    }
}
