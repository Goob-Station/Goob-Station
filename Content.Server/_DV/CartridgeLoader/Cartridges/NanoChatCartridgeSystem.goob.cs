using Content.Goobstation.Common.Economy;
using Content.Shared._DV.CartridgeLoader.Cartridges;
using Content.Shared._DV.NanoChat;
using Content.Shared.Database;

namespace Content.Server._DV.CartridgeLoader.Cartridges;

public sealed partial class NanoChatCartridgeSystem : EntitySystem // Allll larp
{

    /// <summary>
    /// Delivers a message from an anonymous (numberless) sender directly to a recipient's card,
    /// Use this when there is no real sender card.
    /// </summary>
    public void DeliverAnonymousMessage(
        Entity<NanoChatCardComponent> recipient,
        uint senderNumber,
        string senderName,
        string content)
    {
        var message = new NanoChatMessage(_timing.CurTime, content, senderNumber);

        _nanoChat.SetRecipient((recipient, recipient.Comp), senderNumber,
            new NanoChatRecipient(senderNumber, senderName));

        _nanoChat.AddMessage((recipient, recipient.Comp), senderNumber, message);

        HandleUnreadNotification(recipient, message, senderNumber);

        var msgEv = new NanoChatMessageReceivedEvent(recipient);
        RaiseLocalEvent(ref msgEv);
        UpdateUIForCard(recipient);
    }

    private void GoobHandleSendMoney(Entity<NanoChatCartridgeComponent> cartridge,
        Entity<NanoChatCardComponent> card,
        NanoChatUiMessageEvent msg)
    {
        if (msg.RecipientNumber is not { } recipientNumber
            || card.Comp.Number is not { } senderNumber
            || recipientNumber == senderNumber
            || !int.TryParse(msg.Content, out var amount)
            || amount <= 0
            || !EnsureRecipientExists(card, recipientNumber))
            return;

        var (deliveryFailed, recipients) = AttemptMessageDelivery(cartridge, recipientNumber);
        var content = Loc.GetString("nano-chat-money-content", ("amount", amount));
        var message = new NanoChatMessage(_timing.CurTime, content, senderNumber, deliveryFailed)
        {
            GoobTransferAmount = amount,
        };

        if (!deliveryFailed)
        {
            var ev = new NanoChatMoneySendEvent(msg.Actor, card, senderNumber, recipientNumber, amount);
            RaiseLocalEvent(ref ev);
            if (ev.TransferId == 0)
                return;

            message = message with { GoobTransferId = ev.TransferId, GoobTransferStatus = NanoChatTransferStatus.Pending };
        }

        _nanoChat.AddMessage((card, card.Comp), recipientNumber, message);
        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(msg.Actor):user} sent {amount} spesos over NanoChat to #{recipientNumber:D4}{(deliveryFailed ? " [DELIVERY FAILED]" : "")}");

        var msgEv = new NanoChatMessageReceivedEvent(card);
        RaiseLocalEvent(ref msgEv);

        if (deliveryFailed)
            return;

        foreach (var recipient in recipients)
        {
            DeliverMessageToRecipient(card, recipient, message);
        }
    }

    private void GoobHandleResolveMoney(Entity<NanoChatCardComponent> card, NanoChatUiMessageEvent msg)
    {
        if (card.Comp.Number is not { } number || !int.TryParse(msg.Content, out var transferId))
            return;

        var accept = msg.Type == NanoChatUiMessageType.GoobAcceptMoney;
        var ev = new NanoChatMoneyResolveEvent(msg.Actor, card, number, transferId, accept);
        RaiseLocalEvent(ref ev);
        if (!ev.Resolved)
            return;

        var status = ev.Cancelled
            ? NanoChatTransferStatus.Cancelled
            : accept ? NanoChatTransferStatus.Accepted : NanoChatTransferStatus.Declined;

        var query = EntityQueryEnumerator<NanoChatCardComponent>();
        while (query.MoveNext(out var uid, out var other))
        {
            var changed = false;
            foreach (var messages in other.Messages.Values)
            {
                for (var i = 0; i < messages.Count; i++)
                {
                    if (messages[i].GoobTransferId != transferId)
                        continue;

                    messages[i] = messages[i] with { GoobTransferStatus = status };
                    changed = true;
                }
            }

            if (!changed)
                continue;

            Dirty(uid, other);
            UpdateUIForCard(uid);
        }
    }
}
