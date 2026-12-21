using Content.Goobstation.Shared.Power.PTL;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Power.PTL.UI;

public sealed class PTLBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private PTLWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PTLWindow>();
        _window.OnToggleInput += () => SendMessage(new PTLToggleInputMessage());
        _window.OnToggleOutput += () => SendMessage(new PTLToggleOutputMessage());
        _window.OnSetInput += (number, unit) => SendMessage(new PTLSetInputMessage(number, unit));
        _window.OnSetOutput += (number, unit) => SendMessage(new PTLSetOutputMessage(number, unit));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is PTLBoundUserInterfaceState cast)
            _window?.UpdateState(cast);
    }
}
