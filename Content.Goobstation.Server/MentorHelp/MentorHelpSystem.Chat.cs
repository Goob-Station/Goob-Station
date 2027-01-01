using Content.Goobstation.Shared.MentorHelp;
using Content.Shared.Chat;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Goobstation.Server.MentorHelp;

public sealed partial class MentorHelpSystem
{
    private const string TicketSound = "/Audio/Machines/high_tech_confirm.ogg";
    private const string MessageSound = "/Audio/Machines/twobeep.ogg";
    private const float SoundVolume = -4f;

    private readonly HashSet<ICommonSession> _recipients = new();

    private void SendChat(MentorTicket ticket, MentorTicketMessage message, ICommonSession? sender)
    {
        var source = EntityUid.Invalid;
        _recipients.Clear();

        if (_player.TryGetSessionById(ticket.Player, out var player))
            _recipients.Add(player);

        if (_player.TryGetSessionById(ticket.Mentor, out var mentor))
            _recipients.Add(mentor);

        if (sender != null)
        {
            _recipients.Add(sender);

            if (sender.UserId == ticket.Mentor && _hologram.TryGetHologram(ticket, out var hologram))
            {
                source = hologram;
                _hologram.AddObservers(hologram, _recipients);
            }
        }

        var text = FormattedMessage.EscapeText(message.Text);
        var wrapped = message.Kind == MentorMessageKind.System
            ? Loc.GetString("mentor-help-chat-system", ("message", text))
            : Loc.GetString("mentor-help-chat-message", ("name", FormattedMessage.EscapeText(message.Sender)), ("message", text));

        foreach (var session in _recipients)
        {
            if (session.Status != SessionStatus.InGame)
                continue;

            var sound = session == sender || source.IsValid() ? null : MessageSound;
            _chat.ChatMessageToOne(ChatChannel.Mentor,
                message.Text,
                wrapped,
                source,
                false,
                session.Channel,
                audioPath: sound,
                audioVolume: SoundVolume,
                author: sender?.UserId);
        }
    }

    private void PingMentors(MentorTicket ticket, string text, NetUserId? except = null)
    {
        var wrapped = Loc.GetString("mentor-help-chat-system", ("message", FormattedMessage.EscapeText(text)));

        foreach (var session in GetOnlineMentors())
        {
            if (session.UserId == ticket.Player || session.UserId == except)
                continue;

            _chat.ChatMessageToOne(ChatChannel.Mentor,
                text,
                wrapped,
                EntityUid.Invalid,
                false,
                session.Channel,
                audioPath: TicketSound,
                audioVolume: SoundVolume);
        }
    }
}
