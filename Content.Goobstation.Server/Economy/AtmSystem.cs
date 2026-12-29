using Content.Goobstation.Shared.Economy;
using Content.Server.Popups;
using Content.Server.Power.EntitySystems;
using Content.Server.Stack;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Content.Shared.UserInterface;
using Content.Server.Administration.Logs;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;

namespace Content.Goobstation.Server.Economy;

public sealed partial class AtmSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AtmComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<AtmComponent, BeforeActivatableUIOpenEvent>(OnBeforeUiOpen);
        SubscribeLocalEvent<AtmComponent, AtmWithdrawMessage>(OnWithdraw);
    }

    private void OnInteractUsing(Entity<AtmComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled
            || !TryComp<StackComponent>(args.Used, out var stack)
            || stack.StackTypeId != ent.Comp.CashType)
            return;

        args.Handled = true;

        if (!_power.IsPowered(ent.Owner))
            return;

        if (!_bank.TryGetUserAccount(args.User, out var account, out var station, out _))
        {
            _popup.PopupEntity(Loc.GetString("atm-no-account"), ent, args.User);
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            return;
        }

        var amount = stack.Count;
        QueueDel(args.Used);
        _bank.ChangeBalance(station.Value, account, amount, Loc.GetString("bank-transaction-atm-deposit"));
        _audio.PlayPvs(ent.Comp.DepositSound, ent);
        _popup.PopupEntity(Loc.GetString("atm-deposited", ("amount", amount), ("balance", account.Balance)), ent, args.User);

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.User):user} deposited {amount} spesos into account {account.Number} ({account.OwnerName}) at {ToPrettyString(ent):atm}");

        UpdateUi(ent, args.User);
    }

    private void OnBeforeUiOpen(Entity<AtmComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateUi(ent, args.User);
    }

    private void OnWithdraw(Entity<AtmComponent> ent, ref AtmWithdrawMessage args)
    {
        if (!_power.IsPowered(ent.Owner)
            || args.Amount <= 0
            || args.Amount > ent.Comp.MaxWithdraw
            || !_bank.TryGetUserAccount(args.Actor, out var account, out var station, out _)
            || !_bank.TryWithdraw(station.Value, account, args.Amount, Loc.GetString("bank-transaction-atm-withdraw")))
        {
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            UpdateUi(ent, args.Actor);
            return;
        }

        var cash = _stack.SpawnAtPosition(args.Amount, ent.Comp.CashType, Transform(ent).Coordinates);
        _hands.PickupOrDrop(args.Actor, cash);
        _audio.PlayPvs(ent.Comp.WithdrawSound, ent);

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):user} withdrew {args.Amount} spesos from account {account.Number} ({account.OwnerName}) at {ToPrettyString(ent):atm}");

        UpdateUi(ent, args.Actor);
    }

    private void UpdateUi(Entity<AtmComponent> ent, EntityUid user)
    {
        AtmBuiState state;
        if (_bank.TryGetUserAccount(user, out var account, out _, out _))
            state = new AtmBuiState(true, account.OwnerName, account.Number, account.Balance, ent.Comp.MaxWithdraw);
        else
            state = new AtmBuiState(false, string.Empty, 0, 0, ent.Comp.MaxWithdraw);

        _ui.SetUiState(ent.Owner, AtmUiKey.Key, state);
    }
}
