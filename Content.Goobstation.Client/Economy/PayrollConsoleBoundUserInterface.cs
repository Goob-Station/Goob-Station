using Content.Goobstation.Shared.Economy;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Economy;

public sealed partial class PayrollConsoleBoundUserInterface : BoundUserInterface
{
    private PayrollConsoleWindow? _window;

    public PayrollConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PayrollConsoleWindow>();
        _window.OnSetWage += (department, wage) => SendMessage(new PayrollSetWageMessage(department, wage));
        _window.OnSetMultiplier += (account, multiplier) => SendMessage(new PayrollSetMultiplierMessage(account, multiplier));
        _window.OnBonus += (account, amount, reason) => SendMessage(new PayrollBonusMessage(account, amount, reason));
        _window.OnLinkCard += account => SendMessage(new PayrollLinkCardMessage(account));
        _window.OnUnlinkCard += account => SendMessage(new PayrollUnlinkCardMessage(account));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is PayrollConsoleBuiState payroll)
            _window?.UpdateState(payroll);
    }
}
