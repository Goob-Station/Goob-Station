using Content.Goobstation.Shared.Security.Tickets;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Security.Tickets;

public sealed partial class TicketPrinterBoundUserInterface : BoundUserInterface
{
    private TicketPrinterWindow? _window;

    public TicketPrinterBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<TicketPrinterWindow>();
        _window.OnRefresh += () => SendMessage(new TicketPrinterRefreshMessage());
        _window.OnIssue += (target, crime) => SendMessage(new TicketPrinterIssueMessage(target, crime));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is TicketPrinterBuiState printer)
            _window?.UpdateState(printer);
    }
}
