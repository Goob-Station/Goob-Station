using Robust.Shared.Audio;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Silicon.Bots;

[RegisterComponent]
public sealed partial class HygienebotComponent : Component
{
    [DataField]
    public List<BotVoiceLine> FoundLines = new();

    [DataField]
    public List<BotVoiceLine> ThreatLines = new();

    [DataField]
    public List<BotVoiceLine> DoneLines = new();

    [DataField]
    public int FrustrationLimit = 8;

    [DataField]
    public int AngerThreshold = 5;

    [DataField]
    public TimeSpan FoundCooldown = TimeSpan.FromSeconds(30);

    [DataField]
    public float WashRate = 1.5f;

    [DataField]
    public TimeSpan SprayLinger = TimeSpan.FromSeconds(0.75);

    [DataField]
    public float WashRadius = 0.75f;

    [DataField]
    public float IgniteStacks = 3f;

    [DataField]
    public TimeSpan EmaggedIgnoreDuration = TimeSpan.FromMinutes(5);

    [DataField]
    public SoundSpecifier WashStartSound = new SoundPathSpecifier("/Audio/_Goobstation/Machines/Shower/shower_start.ogg");

    [DataField]
    public SoundSpecifier WashEndSound = new SoundPathSpecifier("/Audio/_Goobstation/Machines/Shower/shower_end.ogg");

    [DataField]
    public SoundSpecifier BurnSound = new SoundPathSpecifier("/Audio/Effects/fire.ogg");

    [DataField]
    public SoundSpecifier EmagSparkSound = new SoundCollectionSpecifier("sparks")
    {
        Params = AudioParams.Default.WithVolume(8f)
    };

    [ViewVariables]
    public int Frustration;

    [ViewVariables]
    public EntityUid? Target;

    [ViewVariables]
    public TimeSpan LastFound;

    [ViewVariables]
    public TimeSpan? SprayEnd;

    [ViewVariables]
    public HygienebotSpray Spray;
}

[Serializable, NetSerializable]
public enum HygienebotVisuals : byte
{
    Spray,
}

[Serializable, NetSerializable]
public enum HygienebotSpray : byte
{
    None,
    Water,
    Fire,
}
