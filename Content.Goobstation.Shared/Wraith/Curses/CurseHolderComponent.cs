using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Wraith.Curses;

/// <summary>
/// This component marks the user as an entity that has Curses on them
/// </summary>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState]
public sealed partial class CurseHolderComponent : Component
{
    /// <summary>
    /// The curses the user currently has.
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<ProtoId<CursePrototype>> ActiveCurses = new();

    /// <summary>
    ///  Stores the timespans of the curses
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public Dictionary<ProtoId<CursePrototype>, TimeSpan> CurseUpdate = new();

    [ViewVariables, AutoNetworkedField]
    public List<ProtoId<CurseStatusIconPrototype>> CurseStatusIcons = new();

    /// <summary>
    /// The entity that cursed us
    /// </summary>
    [ViewVariables]
    public EntityUid? Curser;

    /// <summary>
    /// How long it takes someone who isn't a bible user to cleanse the curses
    /// </summary>
    [DataField]
    public TimeSpan UntrainedCleanseDelay = TimeSpan.FromSeconds(30);

    [DataField]
    public SoundSpecifier CleanseSound = new SoundPathSpecifier("/Audio/Effects/holy.ogg");
}
