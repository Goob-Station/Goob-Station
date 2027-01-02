using Content.Shared.Hands.Components;

namespace Content.Client.UserInterface.Systems.Inventory.Controls;

public sealed partial class ItemStatusPanel
{
    private static readonly Color DisabledText = Color.FromHex("#FF8080");

    private LocId? _disabledReason;

    public void SetDisabled(LocId? reason)
    {
        if (_disabledReason == reason)
            return;

        _disabledReason = reason;
        ItemNameLabel.FontColorOverride = reason == null ? null : DisabledText;

        if (_entity == null)
            UpdateEmptyLabel(_hand);
    }

    private void UpdateEmptyLabel(Hand? hand)
    {
        var label = _disabledReason ?? hand?.EmptyLabel;
        ItemNameLabel.Visible = label != null;
        NoItemLabel.Visible = label == null;
        ItemNameLabel.Text = label is { } text ? Loc.GetString(text) : "";
    }
}
