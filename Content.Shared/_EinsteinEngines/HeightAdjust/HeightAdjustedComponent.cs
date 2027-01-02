namespace Content.Shared._EinsteinEngines.HeightAdjust;

[RegisterComponent, Access(typeof(HeightAdjustSystem))]
public sealed partial class HeightAdjustedComponent : Component
{
    [DataField]
    public Dictionary<string, float> HitboxScales = new();

    [DataField]
    public float ZoomScale = 1f;
}
