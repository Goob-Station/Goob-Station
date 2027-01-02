using System.Numerics;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Particles;

[RegisterComponent]
public sealed partial class AppearanceParticlesComponent : Component
{
    [DataField(required: true)]
    public Enum Key = default!;

    [DataField]
    public Enum? RequiredKey;

    [DataField]
    public Dictionary<string, List<ProtoId<ParticleEffectPrototype>>> States = new();

    [DataField]
    public Dictionary<string, List<ProtoId<ParticleEffectPrototype>>> PlacedStates = new();

    [DataField]
    public List<ProtoId<ParticleEffectPrototype>> EndEffects = new();

    [DataField]
    public Vector2? IconPixel;

    [DataField]
    public Vector2 Offset;

    [DataField]
    public Vector2? Direction;

    [DataField]
    public Dictionary<string, Dictionary<Direction, Vector2>> HeldPixels = new();

    [DataField]
    public bool TintFromLight;
}
