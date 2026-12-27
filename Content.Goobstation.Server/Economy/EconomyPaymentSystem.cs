using Content.Goobstation.Shared.Economy;
using Content.Server.Cargo.Systems;
using Content.Server.Popups;
using Content.Server.Stack;
using Content.Server.Station.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Robust.Shared.Audio.Systems;

namespace Content.Goobstation.Server.Economy;

public sealed partial class EconomyPaymentSystem : EntitySystem
{
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private StationSystem _station = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CashCreditComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<CashCreditComponent, CashCreditEjectMessage>(OnEject);
    }

    private void OnInteractUsing(Entity<CashCreditComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled
            || !ent.Comp.AcceptsCash
            || !TryComp<StackComponent>(args.Used, out var stack)
            || stack.StackTypeId != ent.Comp.CashType)
            return;

        args.Handled = true;
        ent.Comp.Credit += stack.Count;
        QueueDel(args.Used);
        Dirty(ent);
        _audio.PlayPvs(ent.Comp.InsertSound, ent);
        _popup.PopupEntity(Loc.GetString("cash-credit-inserted", ("amount", stack.Count), ("credit", ent.Comp.Credit)), ent, args.User);
        RaiseCreditChanged(ent);
    }

    private void OnEject(Entity<CashCreditComponent> ent, ref CashCreditEjectMessage args)
    {
        if (ent.Comp.Credit <= 0)
            return;

        var cash = _stack.SpawnAtPosition(ent.Comp.Credit, ent.Comp.CashType, Transform(ent).Coordinates);
        _hands.PickupOrDrop(args.Actor, cash);
        ent.Comp.Credit = 0;
        Dirty(ent);
        RaiseCreditChanged(ent);
    }

    private void RaiseCreditChanged(Entity<CashCreditComponent> ent)
    {
        var ev = new CashCreditChangedEvent(ent.Comp.Credit);
        RaiseLocalEvent(ent, ref ev);
    }

    public bool TryPay(EntityUid machine, EntityUid user, int price, string description, EntityUid? card = null)
    {
        if (price <= 0)
            return true;

        if (TryComp<CashCreditComponent>(machine, out var credit) && credit.Credit >= price)
        {
            credit.Credit -= price;
            Dirty(machine, credit);
            RaiseCreditChanged((machine, credit));
            return true;
        }

        BankAccount? account;
        Entity<StationEconomyComponent>? station;
        var found = card is { } id
            ? _bank.TryGetAccount(id, out account, out station)
            : _bank.TryGetUserAccount(user, out account, out station, out _);

        if (!found || account == null || station == null)
        {
            _popup.PopupEntity(Loc.GetString("economy-payment-no-account", ("price", price)), machine, user);
            return false;
        }

        if (_bank.TryWithdraw(station.Value, account, price, description))
            return true;

        _popup.PopupEntity(Loc.GetString("economy-payment-insufficient", ("price", price), ("balance", account.Balance)), machine, user);
        return false;
    }

    public void DepositToTreasury(EntityUid source, int amount)
    {
        if (amount <= 0
            || _station.GetOwningStation(source) is not { } station
            || !TryComp<StationBankAccountComponent>(station, out var bank))
            return;

        var account = TryComp<StationEconomyComponent>(station, out var economy) ? economy.TreasuryAccount : bank.PrimaryAccount;
        _cargo.UpdateBankAccount((station, bank), amount, account);
    }
}

[ByRefEvent]
public readonly record struct CashCreditChangedEvent(int Credit);
