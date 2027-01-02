using System.Linq;
using Content.Goobstation.Shared.MentorHelp;
using Robust.Client.Player;

namespace Content.Goobstation.Client.MentorHelp;

public sealed partial class MentorHelpSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;

    public readonly Dictionary<int, MentorTicketState> Tickets = new();

    public bool CanMentor { get; private set; }
    public bool CanModerate { get; private set; }

    public event Action? Updated;
    public event Action<int>? MessageReceived;

    public bool HasActiveTicket()
    {
        var user = _player.LocalUser;
        return user != null
               && Tickets.Values.Any(ticket => ticket.Status != MentorTicketStatus.Closed
                                               && (ticket.Player == user || ticket.Mentor == user));
    }

    public void SendMessage(int? ticket, string text)
    {
        RaiseNetworkEvent(new MentorTicketSendRequest(ticket, text));
    }

    public void SendAction(int ticket, MentorTicketAction action)
    {
        RaiseNetworkEvent(new MentorTicketActionRequest(ticket, action));
    }

    [SubscribeNetworkEvent]
    private void OnAccess(MentorAccessEvent ev)
    {
        CanMentor = ev.CanMentor;
        CanModerate = ev.CanModerate;
        Updated?.Invoke();
    }

    [SubscribeNetworkEvent]
    private void OnTicketUpdated(MentorTicketUpdatedEvent ev)
    {
        Tickets[ev.Ticket.Id] = ev.Ticket;
        Updated?.Invoke();
    }

    [SubscribeNetworkEvent]
    private void OnTicketRemoved(MentorTicketRemovedEvent ev)
    {
        if (Tickets.Remove(ev.Ticket))
            Updated?.Invoke();
    }

    [SubscribeNetworkEvent]
    private void OnTicketMessage(MentorTicketMessageEvent ev)
    {
        if (!Tickets.TryGetValue(ev.Ticket, out var ticket))
            return;

        ticket.Messages.Add(ev.Message);
        Updated?.Invoke();
        MessageReceived?.Invoke(ev.Ticket);
    }
}
