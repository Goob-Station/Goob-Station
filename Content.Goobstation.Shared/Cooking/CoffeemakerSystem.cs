using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class CoffeemakerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    [Dependency] private EntityQuery<CoffeeCartridgeComponent> _cartridgeQuery;

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<CoffeemakerComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("coffeemaker-brew"),
            Disabled = ent.Comp.BrewingUntil != null,
            Act = () => TryBrew(ent, user),
            Priority = 2,
        });

        foreach (var stock in ent.Comp.Stock)
        {
            if (stock.Count <= 0)
                continue;

            var entry = stock;
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("coffeemaker-take", ("item", ProtoMan.Index(stock.Entity).Name)),
                Act = () => TakeStock(ent, entry, user),
            });
        }
    }

    public bool TryBrew(Entity<CoffeemakerComponent> ent, EntityUid? user)
    {
        string? error = null;
        var pot = _slots.GetItemOrNull(ent, ent.Comp.PotSlot);
        var cartridge = _slots.GetItemOrNull(ent, ent.Comp.CartridgeSlot);

        if (ent.Comp.BrewingUntil != null)
            error = "coffeemaker-busy";
        else if (!_power.IsPowered(ent.Owner))
            error = "coffeemaker-unpowered";
        else if (cartridge == null || !_cartridgeQuery.TryComp(cartridge, out var cart))
            error = "coffeemaker-no-cartridge";
        else if (cart.Charges <= 0)
            error = "coffeemaker-cartridge-empty";
        else if (pot == null || !_solution.TryGetRefillableSolution(pot.Value, out _, out var solution))
            error = "coffeemaker-no-pot";
        else if (solution.AvailableVolume <= 0)
            error = "coffeemaker-pot-full";

        if (error != null)
        {
            if (user != null)
                _popup.PopupClient(Loc.GetString(error), ent, user.Value);
            return false;
        }

        ent.Comp.BrewingUntil = _timing.CurTime + ent.Comp.BrewTime;
        Dirty(ent);
        _audio.PlayPredicted(ent.Comp.BrewSound, ent, user);
        return true;
    }

    private void TakeStock(Entity<CoffeemakerComponent> ent, CoffeemakerStock stock, EntityUid user)
    {
        if (stock.Count <= 0)
            return;

        stock.Count--;
        Dirty(ent);

        if (_net.IsClient)
            return;

        var spawned = SpawnAtPosition(stock.Entity, Transform(ent).Coordinates);
        _hands.PickupOrDrop(user, spawned);
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<CoffeemakerComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || MetaData(args.Used).EntityPrototype?.ID is not { } proto)
            return;

        foreach (var stock in ent.Comp.Stock)
        {
            if (stock.Entity.Id != proto)
                continue;

            args.Handled = true;
            if (stock.Count >= stock.Max)
            {
                _popup.PopupClient(Loc.GetString("coffeemaker-stock-full"), ent, args.User);
                return;
            }

            stock.Count++;
            Dirty(ent);
            QueueDel(args.Used);
            return;
        }
    }

    [SubscribeLocalEvent]
    private void OnInserted(Entity<CoffeemakerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdateVisuals(ent);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<CoffeemakerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        UpdateVisuals(ent);
    }

    private void UpdateVisuals(Entity<CoffeemakerComponent> ent)
    {
        var pot = CoffeemakerPotState.None;
        if (_slots.GetItemOrNull(ent, ent.Comp.PotSlot) is { } potEnt)
        {
            pot = _solution.TryGetRefillableSolution(potEnt, out _, out var solution) && solution.Volume > 0
                ? CoffeemakerPotState.Full
                : CoffeemakerPotState.Empty;
        }

        _appearance.SetData(ent, CoffeemakerVisuals.Pot, pot);
        _appearance.SetData(ent, CoffeemakerVisuals.Cartridge, _slots.GetItemOrNull(ent, ent.Comp.CartridgeSlot) != null);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<CoffeemakerComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (_slots.GetItemOrNull(ent, ent.Comp.CartridgeSlot) is { } cartridge && _cartridgeQuery.TryComp(cartridge, out var cart))
            args.PushMarkup(Loc.GetString("coffeemaker-examine-cartridge", ("charges", cart.Charges)));

        foreach (var stock in ent.Comp.Stock)
        {
            args.PushMarkup(Loc.GetString("coffeemaker-examine-stock", ("item", ProtoMan.Index(stock.Entity).Name), ("count", stock.Count)));
        }
    }

    [SubscribeLocalEvent]
    private void OnCartridgeExamined(Entity<CoffeeCartridgeComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("coffee-cartridge-examine", ("charges", ent.Comp.Charges)));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<CoffeemakerComponent>();
        while (query.MoveNext(out var uid, out var maker))
        {
            if (maker.BrewingUntil is not { } until || now < until)
                continue;

            maker.BrewingUntil = null;
            Dirty(uid, maker);
            Brew((uid, maker));
        }
    }

    private void Brew(Entity<CoffeemakerComponent> ent)
    {
        if (_slots.GetItemOrNull(ent, ent.Comp.CartridgeSlot) is not { } cartridge
            || !_cartridgeQuery.TryComp(cartridge, out var cart) || cart.Charges <= 0
            || _slots.GetItemOrNull(ent, ent.Comp.PotSlot) is not { } pot
            || !_solution.TryGetRefillableSolution(pot, out var soln, out _))
            return;

        cart.Charges--;
        Dirty(cartridge, cart);

        foreach (var (reagent, amount) in cart.Reagents)
        {
            _solution.TryAddReagent(soln.Value, reagent, amount);
        }

        _audio.PlayPvs(ent.Comp.DoneSound, ent);
        UpdateVisuals(ent);
    }
}
