using Content.Client.UserInterface.Fragments;
using Content.Goobstation.Shared.Economy;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Economy;

public sealed partial class BankCartridgeUi : UIFragment
{
    private BankCartridgeUiFragment? _fragment;

    public override Control GetUIFragmentRoot()
    {
        return _fragment!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _fragment = new BankCartridgeUiFragment();
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is BankCartridgeUiState bank)
            _fragment?.UpdateState(bank);
    }
}
