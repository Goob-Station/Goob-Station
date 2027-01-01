namespace Content.Client.UserInterface.Systems.Hotbar.Widgets;

public sealed partial class HotbarGui
{
    public void SetPanelDisabledLeft(LocId? reason)
    {
        StatusPanelLeft.SetDisabled(reason);
    }

    public void SetPanelDisabledRight(LocId? reason)
    {
        StatusPanelRight.SetDisabled(reason);
    }
}
