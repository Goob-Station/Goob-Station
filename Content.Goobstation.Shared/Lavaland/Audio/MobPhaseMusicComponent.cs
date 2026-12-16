using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Lavaland.Audio;

/// <summary>
/// Changes the boss music when the mob enters a phase. Keep in mind this is not what actually plays the music, go use BossMusic for that.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class MobPhaseMusicComponent : Component
{
    /// <summary>
    /// Per phase songs.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<int, MobPhaseMusicData> Phases;
}

[DataDefinition]
public sealed partial class MobPhaseMusicData
{
    /// <summary>
    /// If null the last song continues to play, if not then this song will override the previous one.
    /// </summary>
    [DataField]
    public ProtoId<BossMusicPrototype>? Music;

    /// <summary>
    /// Fade the music out during transition into new phase.
    /// </summary>
    [DataField]
    public bool PauseOnTransition;

    [DataField]
    public float PauseFadeTime = 1f;

    /// <summary>
    /// How long it takes to switch out.
    /// </summary>
    [DataField]
    public float SwapFadeTime = 1f;

    /// <summary>
    /// How long it takes for music to resume once transition ends.
    /// </summary>
    [DataField]
    public float? ResumeDelay;

    [DataField]
    public float ResumeFadeTime = 3f;

    /// <summary>
    /// You can leave a custom timestamp here if you want it to resume a certain part of the song. If you just want it to continue as usual then leave null.
    /// </summary>
    [DataField]
    public float? ResumePosition;
}
