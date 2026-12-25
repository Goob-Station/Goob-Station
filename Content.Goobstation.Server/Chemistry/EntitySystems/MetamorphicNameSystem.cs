using Content.Goobstation.Server.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.NameModifier.EntitySystems;

namespace Content.Goobstation.Server.Chemistry.EntitySystems;

public sealed partial class MetamorphicNameSystem : EntitySystem
{
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private NameModifierSystem _nameMod = default!;

    [SubscribeLocalEvent]
    private void OnSolutionChanged(Entity<MetamorphicNameComponent> ent, ref SolutionContainerChangedEvent args)
    {
        if (args.SolutionId != ent.Comp.Solution)
            return;

        var primary = args.Solution.GetPrimaryReagentId()?.Prototype;
        string? current = null;
        if (primary != null && ProtoMan.TryIndex<ReagentPrototype>(primary, out var proto) && proto.MetamorphicSprite != null)
            current = proto.ID;

        if (current == ent.Comp.CurrentReagent?.Id)
            return;

        var meta = MetaData(ent);
        ent.Comp.InitialDescription ??= meta.EntityDescription;
        ent.Comp.CurrentReagent = current;

        var description = current != null && ProtoMan.TryIndex<ReagentPrototype>(current, out var reagent)
            ? reagent.LocalizedDescription
            : ent.Comp.InitialDescription;
        _metaData.SetEntityDescription(ent, description, meta);
        _nameMod.RefreshNameModifiers(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnRefreshNameModifiers(Entity<MetamorphicNameComponent> ent, ref RefreshNameModifiersEvent args)
    {
        if (ent.Comp.CurrentReagent is not { } current || !ProtoMan.Resolve(current, out var reagent))
            return;

        args.AddModifier(ent.Comp.Name, priority: -1, ("reagent", reagent.LocalizedName));
    }
}
