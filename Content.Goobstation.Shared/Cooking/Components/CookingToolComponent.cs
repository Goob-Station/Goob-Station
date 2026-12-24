using Content.Goobstation.Shared.Cooking.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class CookingToolComponent : Component
{
    [DataField(required: true)]
    public ProtoId<CookingMethodPrototype> Method;

    [DataField]
    public float SpeedMultiplier = 1f;

    [DataField]
    public SoundSpecifier? Sound;
}
