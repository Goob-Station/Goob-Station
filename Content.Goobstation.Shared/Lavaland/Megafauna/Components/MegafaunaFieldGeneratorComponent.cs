using Content.Goobstation.Shared.Lavaland.EntityShapes.Shapes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Lavaland.Megafauna.Components;

/// <summary>
/// Generates a square field  around the megafauna then it starts attacking.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MegafaunaFieldGeneratorComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public bool Enabled;

    [ViewVariables, AutoNetworkedField]
    public List<EntityUid> Walls = new();

    [DataField(required: true)]
    public EntityShape WallShape;

    [DataField, AutoNetworkedField]
    public EntProtoId WallId;
}
