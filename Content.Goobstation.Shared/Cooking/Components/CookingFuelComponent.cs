using Content.Shared.Stacks;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CookingFuelComponent : Component
{
    [DataField, AutoNetworkedField]
    public TimeSpan Fuel;

    [DataField]
    public TimeSpan MaxFuel = TimeSpan.FromMinutes(10);

    [DataField]
    public TimeSpan FuelPerItem = TimeSpan.FromSeconds(60);

    [DataField]
    public EntityWhitelist? FuelWhitelist;

    [DataField]
    public Dictionary<ProtoId<StackPrototype>, TimeSpan> FuelStacks = new();

    [DataField]
    public SoundSpecifier? FuelSound = new SoundPathSpecifier("/Audio/Effects/fire.ogg");
}
