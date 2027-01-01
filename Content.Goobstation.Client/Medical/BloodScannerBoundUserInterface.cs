using Content.Goobstation.Shared.Medical.Injuries;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Medical;

public sealed partial class BloodScannerBoundUserInterface : BoundUserInterface
{
    private BloodScannerWindow? _window;

    public BloodScannerBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<BloodScannerWindow>();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is BloodScannerState scan)
            _window?.SetState(scan);
    }
}
