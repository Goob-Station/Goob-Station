using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Medical.Defibrillation;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ManualDefibrillatorComponent : Component
{
    [DataField, AutoNetworkedField]
    public DefibrillatorPower Power = DefibrillatorPower.Standard;

    [ViewVariables, AutoNetworkedField]
    public EntityUid? Patient;

    [DataField]
    public float LeadRange = 3f;
}

[Serializable, NetSerializable]
public enum DefibrillatorPower : byte
{
    Low,
    Standard,
    High,
}

[Serializable, NetSerializable]
public enum ManualDefibrillatorUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class SetDefibrillatorPowerMessage(DefibrillatorPower power) : BoundUserInterfaceMessage
{
    public readonly DefibrillatorPower Power = power;
}
