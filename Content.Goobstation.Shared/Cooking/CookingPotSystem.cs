using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class CookingPotSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [Dependency] private EntityQuery<ItemComponent> _itemQuery;
    [Dependency] private EntityQuery<SolutionTransferComponent> _transferQuery;

    [SubscribeLocalEvent]
    private void OnInit(Entity<CookingPotComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<Container>(ent, ent.Comp.Container);
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<CookingPotComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_itemQuery.HasComp(args.Used) || _transferQuery.HasComp(args.Used)
            || _whitelist.IsWhitelistPass(ent.Comp.Blacklist, args.Used))
            return;

        var container = _container.EnsureContainer<Container>(ent, ent.Comp.Container);
        args.Handled = true;
        if (container.ContainedEntities.Count >= ent.Comp.MaxIngredients)
        {
            _popup.PopupClient(Loc.GetString("cooking-appliance-full", ("appliance", ent)), ent, args.User);
            return;
        }

        if (_hands.TryDropIntoContainer(args.User, args.Used, container))
            _popup.PopupClient(Loc.GetString("cooking-pot-added", ("item", args.Used), ("pot", ent)), ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<CookingPotComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract
            || !_container.TryGetContainer(ent, ent.Comp.Container, out var container)
            || container.ContainedEntities.Count == 0)
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("cooking-pot-eject"),
            Act = () => _container.EmptyContainer(container),
        });
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<CookingPotComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || !_container.TryGetContainer(ent, ent.Comp.Container, out var container)
            || container.ContainedEntities.Count == 0)
            return;

        using (args.PushGroup(nameof(CookingPotComponent)))
        {
            args.PushMarkup(Loc.GetString("cooking-pot-examine-header"));
            foreach (var item in container.ContainedEntities)
            {
                args.PushMarkup(Loc.GetString("cooking-pot-examine-item", ("item", item)));
            }
        }
    }
}
