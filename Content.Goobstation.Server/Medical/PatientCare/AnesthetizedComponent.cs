namespace Content.Goobstation.Server.Medical.PatientCare;

[RegisterComponent]
public sealed partial class AnesthetizedComponent : Component
{
    [ViewVariables]
    public EntityUid Machine;

    [DataField]
    public float Depth;
}
