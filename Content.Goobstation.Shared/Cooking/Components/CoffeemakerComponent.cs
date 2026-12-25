using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CoffeemakerComponent : Component
{
    [DataField]
    public string PotSlot = "coffeepot";

    [DataField]
    public string CartridgeSlot = "cartridge";

    [DataField]
    public TimeSpan BrewTime = TimeSpan.FromSeconds(20);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan? BrewingUntil;

    [DataField, AutoNetworkedField]
    public List<CoffeemakerStock> Stock = new();

    [DataField]
    public SoundSpecifier? BrewSound = new SoundPathSpecifier("/Audio/_Goobstation/Machines/Kitchen/coffeemaker_brew.ogg");

    [DataField]
    public SoundSpecifier? DoneSound = new SoundPathSpecifier("/Audio/Machines/ding.ogg");
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class CoffeemakerStock
{
    [DataField(required: true)]
    public EntProtoId Entity;

    [DataField]
    public int Count;

    [DataField]
    public int Max = 10;
}

[Serializable, NetSerializable]
public enum CoffeemakerVisuals : byte
{
    Pot,
    Cartridge,
}

[Serializable, NetSerializable]
public enum CoffeemakerPotState : byte
{
    None,
    Empty,
    Full,
}
