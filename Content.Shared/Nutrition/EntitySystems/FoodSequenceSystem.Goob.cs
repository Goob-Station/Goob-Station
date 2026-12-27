using System.Numerics;
using System.Text;
using Content.Shared.Item;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.Prototypes;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Shared.Nutrition.EntitySystems;

public sealed partial class FoodSequenceSystem
{
    [Dependency] private SharedContainerSystem _container = default!;

    public const string AnythingContainer = "food_sequence_contents";

    private static readonly ProtoId<FoodSequenceElementPrototype> AnythingLayer = "AnythingItem";

    private static readonly ProtoId<ItemSizePrototype>[] AnythingSizes = { "Small", "Normal", "Large", "Huge", "Ginormous" };

    public bool CanAddElement(Entity<FoodSequenceStartPointComponent> start, EntProtoId element)
    {
        if (start.Comp.Finished
            || !_proto.Resolve(element, out var elementProto)
            || !elementProto.TryGetComponent<FoodSequenceElementComponent>(out var comp, EntityManager.ComponentFactory)
            || !TryGetEntry(start.Comp, comp, out var entry)
            || !_proto.Resolve(entry, out var entryProto))
            return false;

        return start.Comp.FoodLayers.Count < start.Comp.MaxLayers || entryProto.Final;
    }

    public bool TryAddElement(Entity<FoodSequenceStartPointComponent> start, EntityUid element, EntityUid? user = null)
    {
        return TryComp<FoodSequenceElementComponent>(element, out var comp)
               && TryAddFoodElement(start, (element, comp, null), user);
    }

    public bool TryGetEntry(FoodSequenceStartPointComponent start,
        FoodSequenceElementComponent element,
        out ProtoId<FoodSequenceElementPrototype> entry)
    {
        if (element.Entries.TryGetValue(start.Key, out entry))
            return true;

        foreach (var key in start.FallbackKeys)
        {
            if (element.Entries.TryGetValue(key, out entry))
                return true;
        }

        return false;
    }

    private bool CanAddAnything(Entity<FoodSequenceStartPointComponent> start, EntityUid item)
    {
        if (start.Comp.AcceptAll)
            return true;

        return start.Comp.AcceptAnyFood && TryComp<EdibleComponent>(item, out var edible) && edible.Edible == IngestionSystem.Food;
    }

    private bool TryAddAnything(Entity<FoodSequenceStartPointComponent> start, EntityUid item, EntityUid user)
    {
        if (!HasComp<ItemComponent>(item) || HasComp<FoodSequenceStartPointComponent>(item) || _mobState.IsAlive(item)
            || MetaData(item).EntityPrototype is not { } proto)
            return false;

        if (start.Comp.Finished || start.Comp.FoodLayers.Count >= start.Comp.MaxLayers)
        {
            _popup.PopupClient(Loc.GetString("food-sequence-no-space"), start, user);
            return false;
        }

        var offset = _random.NextVector2Box(start.Comp.MinLayerOffset.X, start.Comp.MinLayerOffset.Y, start.Comp.MaxLayerOffset.X, start.Comp.MaxLayerOffset.Y);
        start.Comp.FoodLayers.Add(new FoodSequenceVisualLayer(AnythingLayer, null, start.Comp.AnythingScale, offset)
        {
            EntProto = proto.ID,
            Name = Name(item),
        });
        Dirty(start);

        UpdateFoodName(start);
        UpdateFoodSize(start);
        MergeFlavorProfiles(start, item);
        MergeTags(start, item);

        if (HasComp<EdibleComponent>(item))
        {
            MergeFoodSolutions(start.Owner, item);
            MergeTrash(start.Owner, item);
            PredictedQueueDel(item);
            return true;
        }

        var container = _container.EnsureContainer<Container>(start, AnythingContainer);
        _container.Insert(item, container);
        return true;
    }

    private void UpdateAnythingName(Entity<FoodSequenceStartPointComponent> start)
    {
        if (start.Comp.NameGeneration is not { } generation)
            return;

        var separator = start.Comp.ContentSeparator is { } sep ? Loc.GetString(sep) : "";
        var names = new List<string>();
        foreach (var layer in start.Comp.FoodLayers)
        {
            var name = layer.Name;
            if (name == null && _proto.Resolve(layer.Proto, out var proto) && proto.Name is { } loc)
                name = Loc.GetString(loc);

            if (name != null && !names.Contains(name))
                names.Add(name);
        }

        if (names.Count == 0)
            return;

        var content = new StringBuilder();
        for (var i = 0; i < names.Count; i++)
        {
            if (i > 0)
                content.Append(separator);

            content.Append(names[i]);
        }

        _metaData.SetEntityName(start, Loc.GetString(generation,
            ("prefix", start.Comp.NamePrefix is { } prefix ? Loc.GetString(prefix) : ""),
            ("content", content.ToString()),
            ("suffix", start.Comp.NameSuffix is { } suffix ? Loc.GetString(suffix) : "")));
    }

    private void UpdateFoodSize(Entity<FoodSequenceStartPointComponent> start)
    {
        if (!start.Comp.AcceptAll || !HasComp<ItemComponent>(start))
            return;

        var increment = start.Comp.FoodLayers.Count / 2;
        if (increment <= 0)
            return;

        if (increment > AnythingSizes.Length)
        {
            _transform.DropNextTo(start.Owner, start.Owner);
            RemComp<ItemComponent>(start);
            return;
        }

        _item.SetSize(start, AnythingSizes[increment - 1]);
        _item.SetShape(start, new List<Box2i> { new(0, 0, 1, increment) });
    }

    [SubscribeLocalEvent]
    private void OnAnythingTerminating(Entity<FoodSequenceStartPointComponent> ent, ref EntityTerminatingEvent args)
    {
        if (!_container.TryGetContainer(ent, AnythingContainer, out var container))
            return;

        var xform = Transform(ent);
        if (xform.MapUid is not { } map || TerminatingOrDeleted(map) || TerminatingOrDeleted(xform.ParentUid))
            return;

        _container.EmptyContainer(container, true);
    }
}
