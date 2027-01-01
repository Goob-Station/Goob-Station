using Content.Shared.Damage;
using Content.Shared.Item;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Washing;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class WashingMachineComponent : Component
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(20);

    [DataField, AutoNetworkedField]
    public bool Running;

    [DataField, AutoNetworkedField]
    public bool Bloody;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;

    [DataField]
    public SoundSpecifier RunningSound = new SoundPathSpecifier("/Audio/Machines/spinning.ogg", AudioParams.Default.WithLoop(true).WithVolume(-3f));

    [DataField]
    public SoundSpecifier DoneSound = new SoundPathSpecifier("/Audio/Machines/microwave_done_beep.ogg");

    [DataField]
    public TimeSpan TickInterval = TimeSpan.FromSeconds(2);

    [DataField]
    public float StaminaPerTick = 12f;

    [DataField]
    public DamageSpecifier EmaggedDamagePerTick = new()
    {
        DamageDict = new() { { "Blunt", 10 } },
    };

    [DataField]
    public float ResidueWash = 0.4f;

    [DataField]
    public ProtoId<ItemSizePrototype> MaxMobSize = "Small";

    [ViewVariables]
    public TimeSpan NextTick;

    [ViewVariables]
    public EntityUid? Stream;
}

[Serializable, NetSerializable]
public enum WashingMachineVisuals : byte
{
    Running,
    Bloody,
}

[Serializable, NetSerializable]
public enum WashingMachineVisualLayers : byte
{
    Base,
}
