using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Visuals;

[RegisterComponent, NetworkedComponent]
public sealed partial class DisplayContainedSpriteComponent : Component
{
    [DataField(required: true)]
    public string Container = string.Empty;

    [DataField]
    public Vector2 Offset = Vector2.Zero;

    [DataField]
    public Vector2 Scale = Vector2.One;

    [ViewVariables]
    public List<string> Layers = new();
}
