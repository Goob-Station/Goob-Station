using Content.Shared.Atmos;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Inflatable;

[RegisterComponent]
public sealed partial class GasBalloonComponent : Component
{
    [DataField]
    public GasMixture? Air;

    [DataField]
    public EntProtoId? Remains;
}
