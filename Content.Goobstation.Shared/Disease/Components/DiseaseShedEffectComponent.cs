namespace Content.Goobstation.Shared.Disease.Components;

[RegisterComponent]
public sealed partial class DiseaseShedEffectComponent : ScalingDiseaseEffect
{
    [DataField]
    public float HandLoad = 0.5f;

    [DataField]
    public float WornLoad = 0.2f;
}
