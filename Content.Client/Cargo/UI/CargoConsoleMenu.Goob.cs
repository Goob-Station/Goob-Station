using Content.Client.Message;
using Content.Goobstation.Shared.Economy;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Robust.Shared.Utility;

namespace Content.Client.Cargo.UI;

public sealed partial class CargoConsoleMenu
{
    private bool _goobPersonal;
    private PersonalOrderBalanceMessage? _goobPersonalBalance;

    private void GoobInitialize()
    {
        _goobPersonal = _entityManager.HasComponent<PersonalOrderConsoleComponent>(_owner);
        if (!_goobPersonal)
            return;

        TabContainer.SetTabVisible(1, false);
        AccountNameLabel.SetMarkup(Loc.GetString("personal-order-console-no-account"));
    }

    public void GoobSetPersonalBalance(PersonalOrderBalanceMessage message)
    {
        _goobPersonalBalance = message;
        AccountNameLabel.SetMarkup(message.HasAccount
            ? Loc.GetString("personal-order-console-account", ("name", FormattedMessage.EscapeText(message.OwnerName)), ("number", message.AccountNumber))
            : Loc.GetString("personal-order-console-no-account"));
    }

    private int GoobGetBalance(Entity<StationBankAccountComponent> station, CargoOrderConsoleComponent console)
    {
        if (_goobPersonal)
            return _goobPersonalBalance?.Balance ?? 0;

        var balance = _cargoSystem.GetBalanceFromAccount(station.AsNullable(), console.Account);
        return Math.Max(0, balance - GoobGetReserve(station, console));
    }

    private int GoobGetReserve(EntityUid station, CargoOrderConsoleComponent console)
    {
        if (_goobPersonal
            || !_entityManager.TryGetComponent<StationEconomyComponent>(station, out var economy)
            || economy.TreasuryAccount != console.Account)
            return 0;

        return economy.Reserve;
    }

    private string GoobGetPointsText(EntityUid station, CargoOrderConsoleComponent console, int balance)
    {
        var reserve = GoobGetReserve(station, console);
        return reserve > 0
            ? Loc.GetString("cargo-console-menu-points-amount-reserved", ("amount", balance), ("reserved", reserve))
            : Loc.GetString("cargo-console-menu-points-amount", ("amount", balance));
    }

    private void GoobDecorateOrderRow(CargoOrderRow row, CargoOrderData order)
    {
        if (order.GoobPrepaid)
            row.Title.Text = Loc.GetString("cargo-console-menu-order-row-prepaid", ("title", row.Title.Text ?? string.Empty));
    }
}
