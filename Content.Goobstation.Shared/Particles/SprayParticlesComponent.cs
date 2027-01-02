using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Particles;

[RegisterComponent]
public sealed partial class SprayParticlesComponent : Component
{
    [DataField(required: true)]
    public ProtoId<ParticleEffectPrototype> Effect;

    [DataField]
    public int Count = 70;

    [DataField]
    public Angle Spread = Angle.FromDegrees(14);

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(0.25);
}
