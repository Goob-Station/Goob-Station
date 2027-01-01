using System.Numerics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Systems.Hands.Controls;

public sealed partial class HandButton
{
    private static readonly Color DisabledTint = Color.FromHex("#D04040");

    private bool _disabled;
    private TextureRect? _disabledRect;

    public void SetDisabled(bool disabled)
    {
        if (_disabled == disabled)
            return;

        _disabled = disabled;
        ButtonRect.ModulateSelfOverride = disabled ? DisabledTint : null;

        if (_disabledRect == null)
        {
            AddChild(_disabledRect = new TextureRect
            {
                TextureScale = new Vector2(2, 2),
                MouseFilter = MouseFilterMode.Ignore,
            });
        }

        _disabledRect.Texture = BlockedRect.Texture;
        _disabledRect.Visible = disabled;
    }
}
