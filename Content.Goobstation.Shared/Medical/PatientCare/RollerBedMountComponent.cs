namespace Content.Goobstation.Shared.Medical.PatientCare;

[RegisterComponent]
public sealed partial class RollerBedMountComponent : Component
{
    [DataField]
    public string MonitorSlot = "vitals_monitor";
}
