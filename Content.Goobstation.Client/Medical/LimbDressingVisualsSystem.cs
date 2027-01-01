using System.Linq;
using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Goobstation.Client.Medical;

public sealed partial class LimbDressingVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    private const string OuterClothingLayer = "outerClothing";
    private static readonly ResPath DressingRsi = new("_Goobstation/Mobs/Effects/limb_dressing.rsi");
    private static readonly LimbDressing[] DrawOrder =
    {
        LimbDressing.Gauze,
        LimbDressing.BloodyGauze,
        LimbDressing.Splint,
        LimbDressing.Cast,
    };

    [SubscribeLocalEvent]
    private void OnState(Entity<LimbDressingVisualsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        RemoveLayers(ent, sprite);

        foreach (var (part, dressings) in ent.Comp.Dressings.OrderBy(x => x.Key))
        {
            foreach (var dressing in DrawOrder)
            {
                if ((dressings & dressing) != 0)
                    AddDressing(ent, sprite, part, dressing);
            }
        }
    }

    private void AddDressing(
        Entity<LimbDressingVisualsComponent> ent,
        SpriteComponent sprite,
        HumanoidVisualLayers part,
        LimbDressing dressing)
    {
        int? index = _sprite.LayerMapTryGet((ent.Owner, sprite), OuterClothingLayer, out var outer, false) ? outer : null;
        var key = $"limb-dressing-{part}-{dressing}";
        var layer = _sprite.AddLayer((ent.Owner, sprite), new SpriteSpecifier.Rsi(DressingRsi, $"{dressing}_{part}"), index);
        _sprite.LayerMapSet((ent.Owner, sprite), key, layer);
        ent.Comp.Layers.Add(key);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<LimbDressingVisualsComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent) && TryComp<SpriteComponent>(ent, out var sprite))
            RemoveLayers(ent, sprite);
    }

    private void RemoveLayers(Entity<LimbDressingVisualsComponent> ent, SpriteComponent sprite)
    {
        foreach (var key in ent.Comp.Layers)
        {
            _sprite.RemoveLayer((ent.Owner, sprite), key, false);
        }

        ent.Comp.Layers.Clear();
    }
}
