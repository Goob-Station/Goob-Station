using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.MentorHelp;

[Serializable, NetSerializable]
public enum MentorTicketStatus : byte
{
    Open,
    Claimed,
    Closed,
}

[Serializable, NetSerializable]
public enum MentorTicketAction : byte
{
    Accept,
    Release,
    Close,
    Project,
    Return,
}

[Serializable, NetSerializable]
public enum MentorMessageKind : byte
{
    Player,
    Mentor,
    System,
}

[Serializable, NetSerializable]
public readonly record struct MentorTicketMessage(string Sender, string Text, MentorMessageKind Kind);

[Serializable, NetSerializable]
public sealed class MentorTicketState(
    int id,
    NetUserId player,
    string playerName,
    NetUserId? mentor,
    string? mentorName,
    MentorTicketStatus status,
    bool projecting,
    TimeSpan openedAt,
    List<MentorTicketMessage> messages)
{
    public readonly int Id = id;
    public readonly NetUserId Player = player;
    public readonly string PlayerName = playerName;
    public readonly NetUserId? Mentor = mentor;
    public readonly string? MentorName = mentorName;
    public readonly MentorTicketStatus Status = status;
    public readonly bool Projecting = projecting;
    public readonly TimeSpan OpenedAt = openedAt;
    public readonly List<MentorTicketMessage> Messages = messages;
}
