using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Particles;

[RegisterComponent]
public sealed partial class ParticleEmitterComponent : Component
{
    [DataField(required: true)]
    public ProtoId<ParticleEffectPrototype> Effect;

    [DataField]
    public List<ProtoId<ParticleEffectPrototype>> AdditionalEffects = new();

    [DataField]
    public Color? ColorOverride;

    [DataField]
    public float Intensity = 1f;

    [DataField]
    public bool HideSprite;
}
