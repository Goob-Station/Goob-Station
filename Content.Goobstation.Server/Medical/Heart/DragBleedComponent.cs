using Robust.Shared.Map;

namespace Content.Goobstation.Server.Medical.Heart;

[RegisterComponent]
public sealed partial class DragBleedComponent : Component
{
    [ViewVariables]
    public EntityCoordinates LastPosition;

    [ViewVariables]
    public TimeSpan NextPopup;
}
