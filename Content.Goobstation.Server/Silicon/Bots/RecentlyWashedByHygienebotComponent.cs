namespace Content.Goobstation.Server.Silicon.Bots;

[RegisterComponent]
public sealed partial class RecentlyWashedByHygienebotComponent : Component
{
    [ViewVariables]
    public TimeSpan ExpiresAt;
}
