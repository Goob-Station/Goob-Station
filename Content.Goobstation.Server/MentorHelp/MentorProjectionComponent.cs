using Robust.Shared.Network;

namespace Content.Goobstation.Server.MentorHelp;

[RegisterComponent, Access(typeof(MentorHologramSystem))]
public sealed partial class MentorProjectionComponent : Component
{
    [ViewVariables]
    public int Ticket;

    [ViewVariables]
    public NetUserId Mentor;

    [ViewVariables]
    public NetUserId Player;

    [ViewVariables]
    public EntityUid Mind;

    [ViewVariables]
    public EntityUid? Body;

    [ViewVariables]
    public EntityUid? Target;

    [ViewVariables]
    public MentorReturnMode ReturnMode;

    [ViewVariables]
    public bool GhostVisiting;

    [ViewVariables]
    public bool GhostCanReturn;

    [ViewVariables]
    public TimeSpan? GhostTimeOfDeath;

    [ViewVariables]
    public EntityUid? Highlighted;

    [ViewVariables]
    public TimeSpan HighlightEnd;
}

public enum MentorReturnMode : byte
{
    Body,
    Ghost,
    AdminGhost,
}
