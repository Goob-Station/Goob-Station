using Content.Goobstation.Shared.PAI;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.PAI;

[UsedImplicitly]
public sealed class PaiSettingsBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private PaiSettingsWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PaiSettingsWindow>();
        _window.RangeChanged += range => SendMessage(new PaiSetLeashRangeMessage(range));
        _window.HoloformToggled += allowed => SendMessage(new PaiSetHoloformAllowedMessage(allowed));
        _window.DirectivesSaved += directives => SendMessage(new PaiSetDirectivesMessage(directives));

        if (State is PaiSettingsState state)
            _window.UpdateState(state);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is PaiSettingsState settings)
            _window?.UpdateState(settings);
    }
}
