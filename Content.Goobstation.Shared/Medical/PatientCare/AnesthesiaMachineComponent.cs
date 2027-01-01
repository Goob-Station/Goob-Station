using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Medical.PatientCare;

[RegisterComponent]
public sealed partial class AnesthesiaMachineComponent : Component
{
    [DataField]
    public AnesthesiaDose Dose = AnesthesiaDose.Standard;
}

[Serializable, NetSerializable]
public enum AnesthesiaDose : byte
{
    Light,
    Standard,
    Deep,
}
