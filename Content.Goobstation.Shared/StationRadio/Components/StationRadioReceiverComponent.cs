using Content.Goobstation.Shared.StationRadio.Events;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.StationRadio.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StationRadioReceiverComponent : Component
{
    /// <summary>
    /// The sound entity being played
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? SoundEntity;

    /// <summary>
    /// Is the radio turned on
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Active = true;

    /// <summary>
    /// The current gain set by the ui, only used to retain that value when the ui is reopened
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public float CurrentGain = 1f;

    /// <summary>
    /// Default audio params for the played audio.
    /// </summary>
    [DataField, AutoNetworkedField]
    public AudioParams DefaultParams = AudioParams.Default.WithVolume(3.5f).WithMaxDistance(8f); // 8 is just the edge of the screen usually

    [AutoNetworkedField]
    public StationRadioData? CurrentSongData;
}

[Serializable, NetSerializable]
public sealed class StationRadioPowerPressedMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class StationRadioVolumeChangedMessage(float value) : BoundUserInterfaceMessage
{
    public float Value { get; } = value;
}
