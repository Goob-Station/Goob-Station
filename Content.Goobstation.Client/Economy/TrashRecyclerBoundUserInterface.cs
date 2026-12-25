using Content.Goobstation.Shared.Economy;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Economy;

public sealed partial class TrashRecyclerBoundUserInterface : BoundUserInterface
{
    private TrashRecyclerWindow? _window;

    public TrashRecyclerBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<TrashRecyclerWindow>();
        _window.OnDeposit += () => SendMessage(new TrashRecyclerDepositMessage());
        _window.OnCash += () => SendMessage(new CashCreditEjectMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is TrashRecyclerBuiState recycler)
            _window?.UpdateState(recycler);
    }
}
