using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Medical.Injuries;

[RegisterComponent]
public sealed partial class BloodScannerComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2);

    [DataField]
    public float TearChance = 0.25f;

    [DataField]
    public DamageSpecifier TearDamage = new();

    [DataField]
    public SoundSpecifier? ScanSound;
}

[Serializable, NetSerializable]
public sealed partial class BloodScannerDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public enum BloodScannerUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class BloodScannerState : BoundUserInterfaceState
{
    public readonly string Patient;
    public readonly float BloodLevel;
    public readonly string BloodType;
    public readonly bool LowOxygen;
    public readonly List<ProtoId<ReagentPrototype>> Reagents;

    public BloodScannerState(string patient, float bloodLevel, string bloodType, bool lowOxygen, List<ProtoId<ReagentPrototype>> reagents)
    {
        Patient = patient;
        BloodLevel = bloodLevel;
        BloodType = bloodType;
        LowOxygen = lowOxygen;
        Reagents = reagents;
    }
}
