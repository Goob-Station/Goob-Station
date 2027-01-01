using Robust.Client.UserInterface;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.UserInterface.Controls;

public sealed partial class MenuButton
{
    private Control? CreateTooltip(Control sender)
    {
        if (string.IsNullOrWhiteSpace(ToolTip))
            return null;

        var text = ToolTip;
        if (_function is { } function && _inputManager.TryGetKeyBinding(function, out var binding))
            text = Loc.GetString("menu-button-tooltip-key", ("tooltip", text.TrimEnd('.')), ("key", binding.GetKeyString()));

        return new Tooltip { Text = text, Tracking = TrackingTooltip };
    }
}
