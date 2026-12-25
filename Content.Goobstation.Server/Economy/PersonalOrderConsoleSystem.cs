using Content.Goobstation.Common.Economy;
using Content.Goobstation.Shared.Economy;
using Content.Server.Administration.Logs;
using Content.Server.Popups;
using Content.Shared.Cargo;
using Content.Shared.Database;
using Robust.Server.GameObjects;

namespace Content.Goobstation.Server.Economy;

public sealed partial class PersonalOrderConsoleSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private PayrollSystem _payroll = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CargoOrderPrepayEvent>(OnPrepay);
        SubscribeLocalEvent<PersonalOrderConsoleComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<StationEconomyComponent, CargoOrderPrepaidSettledEvent>(OnSettled);
        SubscribeLocalEvent<StationEconomyComponent, CargoOrderPrepaidRefundEvent>(OnRefund);
        SubscribeLocalEvent<StationEconomyComponent, CargoOrderCancelAttemptEvent>(OnCancelAttempt);
        SubscribeLocalEvent<BankAccountChangedEvent>(OnAccountChanged);
    }

    private void OnPrepay(ref CargoOrderPrepayEvent args)
    {
        if (args.Handled || args.Cancelled || !args.Requested && !HasComp<PersonalOrderConsoleComponent>(args.Console))
            return;

        if (!TryComp<StationEconomyComponent>(args.Station, out var economy))
        {
            if (args.Requested)
            {
                _popup.PopupCursor(Loc.GetString("personal-order-no-account"), args.User);
                args.Cancelled = true;
            }

            return;
        }

        if (!_bank.TryGetUserAccount(args.User, out var account, out var station, out _))
        {
            _popup.PopupCursor(Loc.GetString("personal-order-no-account"), args.User);
            args.Cancelled = true;
            return;
        }

        var product = Loc.GetString(args.Product);
        if (!_bank.TryWithdraw(station.Value, account, args.Cost, Loc.GetString("bank-transaction-cargo-order", ("product", product))))
        {
            _popup.PopupCursor(Loc.GetString("personal-order-insufficient-funds", ("cost", args.Cost), ("balance", account.Balance)), args.User);
            args.Cancelled = true;
            return;
        }

        economy.PrepaidOrders[args.OrderId] = new PrepaidOrder
        {
            Account = account.Number,
            Amount = args.Cost,
            Product = product,
        };
        args.Handled = true;

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.User):user} prepaid {args.Cost} spesos from account {account.Number} ({account.OwnerName}) for cargo order {args.OrderId} ({product})");
    }

    private void OnSettled(Entity<StationEconomyComponent> ent, ref CargoOrderPrepaidSettledEvent args)
    {
        if (!ent.Comp.PrepaidOrders.Remove(args.OrderId, out var prepaid))
            return;

        var change = prepaid.Amount - args.Cost;
        if (change > 0)
            Refund(prepaid, change, Loc.GetString("bank-transaction-cargo-partial-refund", ("product", prepaid.Product)));
    }

    private void OnRefund(Entity<StationEconomyComponent> ent, ref CargoOrderPrepaidRefundEvent args)
    {
        if (!ent.Comp.PrepaidOrders.Remove(args.OrderId, out var prepaid))
            return;

        Refund(prepaid, prepaid.Amount, Loc.GetString("bank-transaction-cargo-refund", ("product", prepaid.Product)));
    }

    private void OnCancelAttempt(Entity<StationEconomyComponent> ent, ref CargoOrderCancelAttemptEvent args)
    {
        if (!ent.Comp.PrepaidOrders.TryGetValue(args.OrderId, out var prepaid))
            return;

        if (_bank.TryGetUserAccount(args.Actor, out var account, out _, out _) && account.Number == prepaid.Account)
        {
            args.Allowed = true;
            return;
        }

        _popup.PopupCursor(Loc.GetString("personal-order-cancel-denied"), args.Actor);
    }

    private void Refund(PrepaidOrder prepaid, int amount, string description)
    {
        if (!_bank.TryFindAccount(prepaid.Account, out var account, out var station))
            return;

        _bank.ChangeBalance(station.Value, account, amount, description);
        _payroll.NotifyAccount(account, Loc.GetString("personal-order-refund-header"), description);
    }

    private void OnUiOpened(Entity<PersonalOrderConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey is CargoConsoleUiKey.Orders)
            SendBalance(ent, args.Actor);
    }

    private void OnAccountChanged(ref BankAccountChangedEvent args)
    {
        var query = EntityQueryEnumerator<PersonalOrderConsoleComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (!_ui.IsUiOpen(uid, CargoConsoleUiKey.Orders))
                continue;

            foreach (var actor in _ui.GetActors(uid, CargoConsoleUiKey.Orders))
            {
                SendBalance(uid, actor);
            }
        }
    }

    private void SendBalance(EntityUid console, EntityUid actor)
    {
        var message = _bank.TryGetUserAccount(actor, out var account, out _, out _)
            ? new PersonalOrderBalanceMessage(true, account.OwnerName, account.Number, account.Balance)
            : new PersonalOrderBalanceMessage(false, string.Empty, 0, 0);

        _ui.ServerSendUiMessage(console, CargoConsoleUiKey.Orders, message, actor);
    }
}
