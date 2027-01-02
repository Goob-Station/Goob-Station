using System.Linq;
using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Common.Chat;
using Content.Goobstation.Shared.MentorHelp;
using Content.Server.Administration;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Server.Players.JobWhitelist;
using Content.Server.Players.RateLimiting;
using Content.Shared.Administration;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Players.RateLimiting;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.MentorHelp;

public sealed partial class MentorHelpSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private JobWhitelistManager _whitelist = default!;
    [Dependency] private PlayerRateLimitManager _rateLimit = default!;
    [Dependency] private MentorHologramSystem _hologram = default!;

    public const string MentorRole = "Mentor";

    private const string RateLimitKey = "MentorHelp";
    private const string ChatFilterChannel = "MentorHelp";

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private readonly Dictionary<int, MentorTicket> _tickets = new();

    private int _nextTicket = 1;
    private int _maxMessageLength;
    private TimeSpan _disconnectTimeout;
    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_config, GoobCVars.MentorHelpMaxMessageLength, value => _maxMessageLength = value, true);
        Subs.CVar(_config, GoobCVars.MentorHelpDisconnectTimeout, value => _disconnectTimeout = TimeSpan.FromSeconds(value), true);

        _rateLimit.Register(RateLimitKey,
            new RateLimitRegistration(GoobCVars.MentorHelpRateLimitPeriod,
                GoobCVars.MentorHelpRateLimitCount,
                OnRateLimited));

        _player.PlayerStatusChanged += OnPlayerStatusChanged;
        _admin.OnPermsChanged += OnPermsChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _player.PlayerStatusChanged -= OnPlayerStatusChanged;
        _admin.OnPermsChanged -= OnPermsChanged;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        foreach (var ticket in _tickets.Values.ToArray())
        {
            if (ticket.PlayerLeftAt is { } left && _timing.CurTime >= left + _disconnectTimeout)
                Close(ticket, Loc.GetString("mentor-help-closed-disconnected"));
        }
    }

    public bool CanModerate(ICommonSession session)
    {
        return session.Status == SessionStatus.InGame && _admin.HasAdminFlag(session, AdminFlags.Adminhelp);
    }

    public bool CanMentor(ICommonSession session)
    {
        return session.Status == SessionStatus.InGame
               && (_whitelist.HasRole(session.UserId, MentorRole) || CanModerate(session));
    }

    public void SetMentor(NetUserId user, string username, bool mentor, ICommonSession? actor)
    {
        var role = new ProtoId<JobPrototype>(MentorRole);
        if (mentor)
            _whitelist.AddWhitelist(user, role);
        else
            _whitelist.RemoveWhitelist(user, role);

        var subject = new MentorTicketParticipants(user, username, null, null);
        var change = mentor ? "added" : "removed";
        if (actor == null)
            _adminLog.Add(LogType.MentorHelp, LogImpact.High, $"Mentor role {change} for {subject:subject} by the server");
        else
            _adminLog.Add(LogType.MentorHelp, LogImpact.High, $"Mentor role {change} for {subject:subject} by {actor:actor}");

        if (_player.TryGetSessionById(user, out var session))
            UpdateAccess(session);
    }

    public IEnumerable<ICommonSession> GetOnlineMentors()
    {
        return _player.Sessions.Where(CanMentor);
    }

    public void RefreshTicket(int id)
    {
        if (_tickets.TryGetValue(id, out var ticket))
            SendTicket(ticket);
    }

    public void SendFromChat(ICommonSession sender, string text)
    {
        if (_hologram.TryGetTicket(sender.UserId, out var projected))
        {
            SendMessage(sender, projected, text);
            return;
        }

        var held = _tickets.Values
            .Where(ticket => ticket.Mentor == sender.UserId)
            .MaxBy(ticket => ticket.LastUsed);

        SendMessage(sender, held?.Id, text);
    }

    public void SendMessage(ICommonSession sender, int? id, string text)
    {
        text = text.Trim();
        if (text.Length == 0 || sender.Status != SessionStatus.InGame)
            return;

        if (_rateLimit.CountAction(sender, RateLimitKey) != RateLimitStatus.Allowed)
            return;

        if (text.Length > _maxMessageLength)
            text = text[.._maxMessageLength];

        MentorTicket? ticket;
        var opened = false;

        if (id is { } ticketId)
        {
            if (!_tickets.TryGetValue(ticketId, out ticket) || !CanWrite(sender, ticket))
                return;
        }
        else
        {
            ticket = GetPlayerTicket(sender.UserId);
            if (ticket == null)
            {
                ticket = new MentorTicket(_nextTicket++, sender.UserId, sender.Name, _timing.CurTime);
                _tickets.Add(ticket.Id, ticket);
                opened = true;
                SendTicket(ticket);
            }
        }

        var chatEv = new PlayerChatMessageEvent(sender, ChatFilterChannel, text);
        RaiseLocalEvent(ref chatEv);

        ticket.LastUsed = _timing.CurTime;

        var kind = sender.UserId == ticket.Player ? MentorMessageKind.Player : MentorMessageKind.Mentor;
        AddMessage(ticket, new MentorTicketMessage(sender.Name, text, kind), sender);

        _adminLog.Add(LogType.MentorHelp, LogImpact.Low,
            $"{sender:actor} wrote in mentor ticket {ticket.Id} ({GetParticipants(ticket):participants}): {text}");

        if (!opened)
            return;

        LogTicket(ticket, sender, "opened");
        PingMentors(ticket, Loc.GetString("mentor-help-ping-opened", ("player", ticket.PlayerName), ("message", text)));

        if (!GetOnlineMentors().Any(session => session.UserId != ticket.Player))
            AddSystemMessage(ticket, Loc.GetString("mentor-help-nobody-online"));
    }

    [SubscribeNetworkEvent]
    private void OnSendRequest(MentorTicketSendRequest msg, EntitySessionEventArgs args)
    {
        if (msg.Text is { } text)
            SendMessage(args.SenderSession, msg.Ticket, text);
    }

    [SubscribeNetworkEvent]
    private void OnActionRequest(MentorTicketActionRequest msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (session.Status != SessionStatus.InGame || !_tickets.TryGetValue(msg.Ticket, out var ticket))
            return;

        switch (msg.Action)
        {
            case MentorTicketAction.Accept:
                TryAccept(session, ticket);
                break;

            case MentorTicketAction.Release when ticket.Mentor == session.UserId:
                Release(ticket, Loc.GetString("mentor-help-released", ("mentor", session.Name)));
                break;

            case MentorTicketAction.Close when CanClose(session, ticket):
                Close(ticket, Loc.GetString("mentor-help-closed", ("name", session.Name)), session);
                break;

            case MentorTicketAction.Project when ticket.Mentor == session.UserId && CanMentor(session):
                if (!_hologram.TryProject(session, ticket, out var reason))
                    _chat.DispatchServerMessage(session, Loc.GetString(reason));
                break;

            case MentorTicketAction.Return when ticket.Mentor == session.UserId:
                _hologram.EndProjection(session.UserId, "mentor-hologram-return-manual");
                break;
        }
    }

    private void OnRateLimited(ICommonSession session)
    {
        _chat.DispatchServerMessage(session, Loc.GetString("mentor-help-rate-limited"), true);
    }

    private void OnPermsChanged(AdminPermsChangedEventArgs args)
    {
        if (args.Player.Status == SessionStatus.InGame)
            UpdateAccess(args.Player);
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        var user = args.Session.UserId;

        switch (args.NewStatus)
        {
            case SessionStatus.InGame:
                if (GetPlayerTicket(user) is { } returned)
                    returned.PlayerLeftAt = null;

                UpdateAccess(args.Session);
                break;

            case SessionStatus.Disconnected:
                ReleaseHeldTickets(user, args.Session.Name);

                if (GetPlayerTicket(user) is not { } ticket)
                    break;

                ticket.PlayerLeftAt = _timing.CurTime;

                if (ticket.Mentor is { } mentor)
                    _hologram.EndProjection(mentor, "mentor-hologram-return-player-gone");

                AddSystemMessage(ticket, Loc.GetString("mentor-help-player-left", ("player", ticket.PlayerName)));
                break;
        }
    }

    private void UpdateAccess(ICommonSession session)
    {
        if (session.Status != SessionStatus.InGame)
            return;

        var canMentor = CanMentor(session);
        if (!canMentor)
            ReleaseHeldTickets(session.UserId, session.Name);

        RaiseNetworkEvent(new MentorAccessEvent(canMentor, CanModerate(session)), session);

        foreach (var ticket in _tickets.Values)
        {
            if (CanView(session, ticket))
                RaiseNetworkEvent(new MentorTicketUpdatedEvent(ticket.GetState(_hologram.IsProjecting(ticket))), session);
            else
                RaiseNetworkEvent(new MentorTicketRemovedEvent(ticket.Id), session);
        }
    }

    private void ReleaseHeldTickets(NetUserId mentor, string name)
    {
        foreach (var ticket in _tickets.Values.ToArray())
        {
            if (ticket.Mentor == mentor)
                Release(ticket, Loc.GetString("mentor-help-released", ("mentor", name)));
        }
    }

    private void TryAccept(ICommonSession session, MentorTicket ticket)
    {
        if (!CanMentor(session))
            return;

        if (ticket.Player == session.UserId)
        {
            _chat.DispatchServerMessage(session, Loc.GetString("mentor-help-accept-own"));
            return;
        }

        if (ticket.Status != MentorTicketStatus.Open)
        {
            _chat.DispatchServerMessage(session, Loc.GetString("mentor-help-accept-taken", ("mentor", ticket.MentorName ?? string.Empty)));
            return;
        }

        ticket.Status = MentorTicketStatus.Claimed;
        ticket.Mentor = session.UserId;
        ticket.MentorName = session.Name;
        ticket.LastUsed = _timing.CurTime;

        LogTicket(ticket, session, "accepted");
        SendTicket(ticket);
        AddSystemMessage(ticket, Loc.GetString("mentor-help-accepted", ("mentor", session.Name)));
    }

    private void Release(MentorTicket ticket, string message)
    {
        if (ticket.Mentor is not { } mentor)
            return;

        _hologram.EndProjection(mentor, "mentor-hologram-return-released");
        _player.TryGetSessionById(mentor, out var session);
        LogTicket(ticket, session, "released");

        ticket.Status = MentorTicketStatus.Open;
        ticket.Mentor = null;
        ticket.MentorName = null;

        if (session != null && session.Status == SessionStatus.InGame && !CanView(session, ticket))
            RaiseNetworkEvent(new MentorTicketRemovedEvent(ticket.Id), session);

        SendTicket(ticket);
        AddSystemMessage(ticket, message);
        PingMentors(ticket, Loc.GetString("mentor-help-ping-released", ("player", ticket.PlayerName)), mentor);
    }

    private void Close(MentorTicket ticket, string message, ICommonSession? actor = null)
    {
        if (ticket.Mentor is { } mentor)
            _hologram.EndProjection(mentor, "mentor-hologram-return-closed");

        LogTicket(ticket, actor, "closed");
        AddSystemMessage(ticket, message);

        var viewers = _player.Sessions.Where(session => CanView(session, ticket)).ToArray();
        ticket.Status = MentorTicketStatus.Closed;
        _tickets.Remove(ticket.Id);

        var state = ticket.GetState(false);
        foreach (var session in viewers)
        {
            if (IsParticipant(session, ticket) || CanModerate(session))
                RaiseNetworkEvent(new MentorTicketUpdatedEvent(state), session);
            else
                RaiseNetworkEvent(new MentorTicketRemovedEvent(ticket.Id), session);
        }
    }

    private void AddMessage(MentorTicket ticket, MentorTicketMessage message, ICommonSession? sender)
    {
        ticket.Messages.Add(message);

        var ev = new MentorTicketMessageEvent(ticket.Id, message);
        foreach (var session in _player.Sessions)
        {
            if (CanView(session, ticket))
                RaiseNetworkEvent(ev, session);
        }

        SendChat(ticket, message, sender);
    }

    private void AddSystemMessage(MentorTicket ticket, string text)
    {
        AddMessage(ticket, new MentorTicketMessage(string.Empty, text, MentorMessageKind.System), null);
    }

    private MentorTicket? GetPlayerTicket(NetUserId user)
    {
        return _tickets.Values.FirstOrDefault(ticket => ticket.Player == user);
    }

    private static bool IsParticipant(ICommonSession session, MentorTicket ticket)
    {
        return ticket.Player == session.UserId || ticket.Mentor == session.UserId;
    }

    private bool CanView(ICommonSession session, MentorTicket ticket)
    {
        if (session.Status != SessionStatus.InGame)
            return false;

        return IsParticipant(session, ticket)
               || CanModerate(session)
               || ticket.Status == MentorTicketStatus.Open && CanMentor(session);
    }

    private bool CanWrite(ICommonSession session, MentorTicket ticket)
    {
        return IsParticipant(session, ticket)
               || ticket.Status == MentorTicketStatus.Claimed && CanModerate(session);
    }

    private bool CanClose(ICommonSession session, MentorTicket ticket)
    {
        return IsParticipant(session, ticket) || CanModerate(session);
    }

    private void SendTicket(MentorTicket ticket)
    {
        var update = new MentorTicketUpdatedEvent(ticket.GetState(_hologram.IsProjecting(ticket)));

        foreach (var session in _player.Sessions)
        {
            if (CanView(session, ticket))
                RaiseNetworkEvent(update, session);
            else if (CanMentor(session))
                RaiseNetworkEvent(new MentorTicketRemovedEvent(ticket.Id), session);
        }
    }

    private void LogTicket(MentorTicket ticket, ICommonSession? actor, string action)
    {
        var participants = GetParticipants(ticket);
        if (actor == null)
            _adminLog.Add(LogType.MentorHelp, LogImpact.Medium, $"Mentor ticket {ticket.Id} ({participants:participants}) was {action} by the server");
        else
            _adminLog.Add(LogType.MentorHelp, LogImpact.Medium, $"Mentor ticket {ticket.Id} ({participants:participants}) was {action} by {actor:actor}");
    }

    public static MentorTicketParticipants GetParticipants(MentorTicket ticket)
    {
        return new MentorTicketParticipants(ticket.Player, ticket.PlayerName, ticket.Mentor, ticket.MentorName);
    }
}
