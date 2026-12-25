using Content.Goobstation.Common.Economy;
using Content.Server._Goobstation.Cargo;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    [Dependency] private MarketSaturationSystem _market = default!;

    private readonly Dictionary<string, float> _goobPendingSales = new();
    private EntityUid? _goobSaleStation;

    private void GoobBeginSaleAppraisal(EntityUid gridUid)
    {
        _goobPendingSales.Clear();
        _goobSaleStation = _station.GetOwningStation(gridUid);
    }

    private double GoobGetSellPrice(EntityUid uid)
    {
        if (_goobSaleStation is not { } station || IsBountyComplete(uid, out _))
            return _pricing.GetPrice(uid);

        return _market.GetSellPrice(station, uid, _goobPendingSales);
    }

    private void GoobCommitSales()
    {
        if (_goobSaleStation is { } station)
            _market.RecordSales(station, _goobPendingSales);

        _goobPendingSales.Clear();
    }

    public int GoobGetSpendableBalance(Entity<StationBankAccountComponent> station, ProtoId<CargoAccountPrototype> account)
    {
        if (!station.Comp.Accounts.TryGetValue(account, out var balance))
            return 0;

        var ev = new TreasuryReserveEvent(account.Id);
        RaiseLocalEvent(station, ref ev);
        return Math.Max(0, balance - ev.Reserve);
    }

    public ProtoId<CargoAccountPrototype> GoobGetPayingAccount(StationBankAccountComponent bank, ProtoId<CargoAccountPrototype> account)
    {
        return GoobResolveAccount(bank, account);
    }

    private bool GoobTryPrepayOrder(EntityUid console, EntityUid user, EntityUid station, CargoOrderData order, bool requested)
    {
        var ev = new CargoOrderPrepayEvent(console, user, station, order.OrderId, order.Price * order.OrderQuantity, order.ProductName, requested);
        RaiseLocalEvent(console, ref ev, true);

        if (ev.Cancelled)
            return false;

        order.GoobPrepaid = ev.Handled;
        return true;
    }

    private void GoobChargeApprovedOrder(Entity<StationBankAccountComponent> station, CargoOrderData order, int cost)
    {
        if (!order.GoobPrepaid)
        {
            UpdateBankAccount(station.AsNullable(), -cost, GoobGetPayingAccount(station.Comp, order.Account));
            return;
        }

        var ev = new CargoOrderPrepaidSettledEvent(order.OrderId, cost);
        RaiseLocalEvent(station, ref ev);
    }

    private void GoobTryCancelPrepaidOrder(EntityUid? station, EntityUid actor, int orderId)
    {
        if (!TryComp<StationBankAccountComponent>(station, out var bank)
            || !TryGetOrderDatabase(station, out var orderDatabase)
            || !orderDatabase.Orders.TryGetValue(bank.PrimaryAccount, out var orders))
            return;

        var order = orders.Find(o => o.OrderId == orderId);
        if (order is not { GoobPrepaid: true, Approved: false })
            return;

        var ev = new CargoOrderCancelAttemptEvent(actor, orderId);
        RaiseLocalEvent(station.Value, ref ev);
        if (!ev.Allowed)
            return;

        RemoveOrder(station.Value, bank.PrimaryAccount, orderId, orderDatabase);
    }

    private void GoobRefundOrder(EntityUid station, CargoOrderData order)
    {
        if (!order.GoobPrepaid || order.Approved)
            return;

        var ev = new CargoOrderPrepaidRefundEvent(order.OrderId);
        RaiseLocalEvent(station, ref ev);
    }
}
