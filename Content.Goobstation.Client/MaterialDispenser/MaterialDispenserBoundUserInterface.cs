using Content.Goobstation.Shared.Economy;
using Content.Goobstation.Shared.MaterialDispenser;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.MaterialDispenser;

public sealed partial class MaterialDispenserBoundUserInterface : BoundUserInterface
{
    private MaterialDispenserWindow? _window;

    public MaterialDispenserBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<MaterialDispenserWindow>();
        _window.OnBuy += (material, sheets) => SendMessage(new MaterialDispenserBuyMessage(material, sheets));
        _window.OnReturnCash += () => SendMessage(new CashCreditEjectMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is MaterialDispenserBuiState dispenser)
            _window?.UpdateState(dispenser);
    }
}
