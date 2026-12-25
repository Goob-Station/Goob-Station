namespace Content.Goobstation.Shared.Contamination;

[RegisterComponent]
public sealed partial class ContaminationComponent : Component
{
    [DataField]
    public float Germs;

    [DataField]
    public float HandGerms;

    [DataField]
    public Dictionary<int, float> Strains = new();

    [DataField]
    public Dictionary<int, float> HandStrains = new();

    [DataField]
    public EntityUid? Patient;

    [DataField]
    public bool PatientWasSterile;

    [DataField]
    public float PrePatientGerms;
}
