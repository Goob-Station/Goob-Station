namespace Content.Goobstation.Server.MassMedia;

[RegisterComponent]
public sealed partial class NewsReaderComponent : Component
{
    [DataField]
    public int ArticleNumber;

    [DataField]
    public bool NotificationOn;
}

[ByRefEvent]
public readonly record struct NewsReaderNotificationEvent(string Title);
