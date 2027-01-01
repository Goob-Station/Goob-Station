using Content.Goobstation.Shared.MentorHelp;
using Content.Shared.Administration.Logs;
using Robust.Shared.Network;

namespace Content.Goobstation.Server.MentorHelp;

public sealed class MentorTicket(int id, NetUserId player, string playerName, TimeSpan openedAt)
{
    public readonly int Id = id;
    public readonly NetUserId Player = player;
    public readonly string PlayerName = playerName;
    public readonly TimeSpan OpenedAt = openedAt;
    public readonly List<MentorTicketMessage> Messages = new();

    public MentorTicketStatus Status = MentorTicketStatus.Open;
    public NetUserId? Mentor;
    public string? MentorName;
    public TimeSpan LastUsed = openedAt;
    public TimeSpan? PlayerLeftAt;

    public MentorTicketState GetState(bool projecting)
    {
        return new MentorTicketState(Id, Player, PlayerName, Mentor, MentorName, Status, projecting, OpenedAt, new List<MentorTicketMessage>(Messages));
    }
}

public readonly record struct MentorTicketParticipants(NetUserId Player, string PlayerName, NetUserId? Mentor, string? MentorName) : IAdminLogsPlayerValue
{
    public IEnumerable<NetUserId> Players
    {
        get
        {
            yield return Player;

            if (Mentor is { } mentor)
                yield return mentor;
        }
    }

    public override string ToString()
    {
        return MentorName == null ? PlayerName : $"{PlayerName}, mentor {MentorName}";
    }
}
