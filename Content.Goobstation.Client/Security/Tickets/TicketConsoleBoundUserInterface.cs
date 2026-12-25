using Content.Goobstation.Shared.Economy;
using Content.Goobstation.Shared.Security.Tickets;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Security.Tickets;

public sealed partial class TicketConsoleBoundUserInterface : BoundUserInterface
{
    private TicketConsoleWindow? _window;

    public TicketConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<TicketConsoleWindow>();
        _window.OnPay += () => SendMessage(new TicketConsolePayMessage());
        _window.OnReturnCash += () => SendMessage(new CashCreditEjectMessage());
        _window.OnSetFine += (crime, fine) => SendMessage(new TicketConsoleSetFineMessage(crime, fine));
        _window.OnCancel += number => SendMessage(new TicketConsoleCancelMessage(number));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is TicketConsoleBuiState console)
            _window?.UpdateState(console);
    }
}
