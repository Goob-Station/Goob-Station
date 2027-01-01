using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Medical.PatientCare;

[RegisterComponent]
public sealed partial class IVDripComponent : Component
{
    [DataField]
    public string BagSlot = "bag";

    [DataField]
    public bool Drawing;

    [DataField]
    public List<FixedPoint2> Rates = new() { 0.5f, 1f, 3f };

    [DataField]
    public int RateIndex = 1;

    [DataField]
    public float MinDonorLevel = 0.75f;

    [DataField]
    public SoundSpecifier? StopSound;

    [ViewVariables]
    public bool Flowing;
}

[RegisterComponent]
public sealed partial class IVBagComponent : Component
{
    [DataField]
    public string Solution = "bag";
}

[Serializable, NetSerializable]
public enum IVDripVisuals : byte
{
    Bag,
    Fill,
    Color,
    Light,
}

[Serializable, NetSerializable]
public enum IVDripLight : byte
{
    Stopped,
    Dripping,
    Drawing,
}
