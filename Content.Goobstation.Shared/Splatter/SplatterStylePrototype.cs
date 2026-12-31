using Content.Goobstation.Shared.Particles;
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Splatter;

[Prototype]
public sealed partial class SplatterStylePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public List<ProtoId<ParticleEffectPrototype>> Droplets = new();

    [DataField]
    public ProtoId<ParticleEffectPrototype>? Mist;

    [DataField]
    public int MistCount = 12;

    [DataField]
    public List<ProtoId<ParticleEffectPrototype>> Chunks = new();

    [DataField]
    public Color? Color;

    [DataField]
    public float ColorBlend;

    [DataField]
    public List<SplatterSpeckle> Speckles = new();

    [DataField]
    public float SpeckleChance = 1f;

    [DataField]
    public float ParticleSpeckleChance;

    [DataField]
    public Color DryTint = Robust.Shared.Maths.Color.White;

    [DataField]
    public Color? DryColor;

    [DataField]
    public float DryColorBlend;

    [DataField]
    public TimeSpan DryTime = TimeSpan.FromMinutes(5);

    [DataField]
    public float Opacity = 1f;

    [DataField]
    public float Gloss = 1f;

    [DataField]
    public float Gravity = 9f;

    [DataField]
    public List<ProtoId<ReagentPrototype>> Reagents = new();

    [DataField]
    public bool Blood;
}

[DataRecord]
public partial record struct SplatterSpeckle()
{
    [DataField(required: true)]
    public Color Color { get; private set; }

    [DataField]
    public float Weight { get; private set; } = 1f;
}

