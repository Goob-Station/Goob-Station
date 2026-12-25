using Content.Goobstation.Shared.Economy;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Economy;

public sealed partial class PaymentTerminalBoundUserInterface : BoundUserInterface
{
    private PaymentTerminalWindow? _window;

    public PaymentTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PaymentTerminalWindow>();
        _window.OnLink += () => SendMessage(new PaymentTerminalLinkMessage());
        _window.OnUnlink += () => SendMessage(new PaymentTerminalUnlinkMessage());
        _window.OnCharge += (amount, memo) => SendMessage(new PaymentTerminalChargeMessage(amount, memo));
        _window.OnCancel += () => SendMessage(new PaymentTerminalCancelMessage());
        Refresh();
    }

    public void Refresh()
    {
        if (EntMan.TryGetComponent<PaymentTerminalComponent>(Owner, out var terminal))
            _window?.Update(terminal);
    }
}
