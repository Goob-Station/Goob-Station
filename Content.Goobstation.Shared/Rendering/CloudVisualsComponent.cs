using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Rendering;

[RegisterComponent]
public sealed partial class CloudVisualsComponent : Component
{
    [DataField]
    public CloudKind Kind = CloudKind.Smoke;

    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, CloudKind> ReagentKinds = new();

    [DataField]
    public float Density = 1f;

    [DataField]
    public Color Color = Color.White;
}

public enum CloudKind : byte
{
    Foam,
    Smoke,
    Bubbles,
}
