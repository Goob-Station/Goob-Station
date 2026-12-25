using Content.Goobstation.Shared.Particles;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Projectiles.ImpactMarks;

[RegisterComponent]
public sealed partial class ImpactDebrisComponent : Component
{
    [DataField]
    public ProtoId<ParticleEffectPrototype>? Debris = "ImpactDebrisSparks";

    [DataField]
    public ProtoId<ParticleEffectPrototype>? Smoke = "ImpactSmoke";
}
