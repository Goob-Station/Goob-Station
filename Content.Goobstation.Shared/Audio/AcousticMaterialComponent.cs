namespace Content.Goobstation.Shared.Audio;

[RegisterComponent]
public sealed partial class AcousticMaterialComponent : Component
{
    [DataField]
    public float Muffling;

    [DataField]
    public float Absorption;
}
