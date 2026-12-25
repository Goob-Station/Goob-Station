namespace Content.Goobstation.Shared.Paint;

[RegisterComponent]
public sealed partial class PaintInhandVisualsComponent : Component
{
    [DataField(required: true)]
    public HashSet<string> Layers = new();
}
