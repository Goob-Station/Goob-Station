namespace Content.Goobstation.Shared.Contamination;

[RegisterComponent]
public sealed partial class SurgeryDebrideStepComponent : Component
{
    [DataField]
    public float Remaining = 5f;
}
