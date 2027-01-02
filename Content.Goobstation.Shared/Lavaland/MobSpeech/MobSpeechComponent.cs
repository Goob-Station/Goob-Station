using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.MobSpeech;

/// <summary>
/// Lets a mob speak random idle lines, lines on phase changes, ordered lines when a player is near and lines for any topic raised on it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class MobSpeechComponent : Component
{
    /// <summary>
    /// Topic spoken at random intervals while idle.
    /// </summary>
    [DataField]
    public ProtoId<MobSpeechTopicPrototype>? IdleTopic;

    [DataField]
    public float MinIdleDelay = 20f;

    [DataField]
    public float MaxIdleDelay = 60f;

    /// <summary>
    /// Topic spoken when the mob changes phase.
    /// </summary>
    [DataField]
    public ProtoId<MobSpeechTopicPrototype>? PhaseChangeTopic;

    [DataField]
    public Dictionary<ProtoId<MobSpeechTopicPrototype>, List<MobSpeechLines>> Topics = new();

    [DataField]
    public List<MobSpeechSequence> Sequences = new();

    /// <summary>
    /// Minimum seconds between any two lines, so lines don't overlap.
    /// </summary>
    [DataField]
    public float MinSpeechGap = 2f;

    /// <summary>
    /// How close a witnessed event (like a player going crit) has to be for the mob to react.
    /// </summary>
    [DataField]
    public float WitnessRange = 10f;

    /// <summary>
    /// How often sequences check for nearby players.
    /// </summary>
    [DataField]
    public float SequenceCheckInterval = 3f;

    [AutoPausedField]
    public TimeSpan NextIdle;

    [AutoPausedField]
    public TimeSpan NextAnySpeech;

    [AutoPausedField]
    public TimeSpan NextSequenceCheck;

    public Dictionary<ProtoId<MobSpeechTopicPrototype>, TimeSpan> TopicCooldowns = new();

    public List<MobSpeechSequenceState> SequenceStates = new();
}

[DataDefinition]
public sealed partial class MobSpeechLines
{
    [DataField(required: true)]
    public List<LocId> Lines;

    /// <summary>
    /// Phases this entry can be used in.
    /// </summary>
    [DataField]
    public List<int> Phases = new();

    [DataField]
    public float Chance = 1f;

    /// <summary>
    /// How long before this topic can be talked about again.
    /// </summary>
    [DataField]
    public float Cooldown;
}

/// <summary>
/// Lines spoken in order to tell a story or something.
/// </summary>
[DataDefinition]
public sealed partial class MobSpeechSequence
{
    [DataField(required: true)]
    public List<LocId> Lines;

    /// <summary>
    /// One is picked and spoken when the sequence continues after being interrupted, like "As I was saying".
    /// </summary>
    [DataField]
    public List<LocId> ResumeLines = new();

    [DataField]
    public List<int> Phases = new();

    [DataField]
    public float Range = 8f;

    [DataField]
    public float StartDelay = 1f;

    [DataField]
    public float LineDelay = 4f;

    /// <summary>
    /// If true, the sequence starts over after the last line instead of finishing.
    /// </summary>
    [DataField]
    public bool Repeat;
}

public sealed class MobSpeechSequenceState
{
    public int Index;
    public bool Active;
    public bool Done;
    public bool Resuming;
    public TimeSpan NextLine;
}
