using Content.Goobstation.Shared.Economy;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Economy;

public sealed partial class AtmBoundUserInterface : BoundUserInterface
{
    private AtmWindow? _window;

    public AtmBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<AtmWindow>();
        _window.OnWithdraw += amount => SendMessage(new AtmWithdrawMessage(amount));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is AtmBuiState atm)
            _window?.UpdateState(atm);
    }
}
