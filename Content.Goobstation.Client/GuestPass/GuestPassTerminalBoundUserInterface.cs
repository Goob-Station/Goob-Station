using Content.Goobstation.Shared.GuestPass;
using Content.Shared.Containers.ItemSlots;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.GuestPass;

[UsedImplicitly]
public sealed class GuestPassTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private GuestPassTerminalWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<GuestPassTerminalWindow>();
        _window.IdButtonPressed += OnIdButtonPressed;
        _window.IssuePressed += (name, reason, duration, access) =>
            SendMessage(new GuestPassIssueMessage(name, reason, duration, access));
        _window.PrintLogPressed += () => SendMessage(new GuestPassPrintLogMessage());

        if (EntMan.TryGetComponent(Owner, out GuestPassTerminalComponent? terminal))
            _window.Setup(terminal);

        Refresh();
    }

    public void Refresh()
    {
        if (_window == null || !EntMan.TryGetComponent(Owner, out GuestPassTerminalComponent? terminal))
            return;

        var system = EntMan.System<GuestPassTerminalSystem>();
        var terminalEnt = (Owner, terminal);
        var id = system.GetInsertedId(terminalEnt);
        var idName = id is { } uid ? EntMan.GetComponent<MetaDataComponent>(uid).EntityName : null;

        _window.UpdateState(terminal, idName, system.IsAuthorized(terminalEnt), system.GetGrantableAccess(terminalEnt));
    }

    private void OnIdButtonPressed()
    {
        if (EntMan.TryGetComponent(Owner, out GuestPassTerminalComponent? terminal))
            SendMessage(new ItemSlotButtonPressedEvent(terminal.IdSlot));
    }
}
