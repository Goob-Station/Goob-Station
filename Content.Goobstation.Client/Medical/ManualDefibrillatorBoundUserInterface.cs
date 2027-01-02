using Content.Goobstation.Shared.Medical.Defibrillation;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Medical;

public sealed partial class ManualDefibrillatorBoundUserInterface : BoundUserInterface
{
    private ManualDefibrillatorWindow? _window;

    public ManualDefibrillatorBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ManualDefibrillatorWindow>();
        _window.SetDefibrillator(Owner);
        _window.OnPowerSelected += power => SendMessage(new SetDefibrillatorPowerMessage(power));
    }
}
