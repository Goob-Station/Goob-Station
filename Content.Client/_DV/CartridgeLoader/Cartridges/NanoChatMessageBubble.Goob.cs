using Content.Client.Message;
using Content.Shared._DV.CartridgeLoader.Cartridges;

namespace Content.Client._DV.CartridgeLoader.Cartridges;

public sealed partial class NanoChatMessageBubble
{
    public event Action<int, bool>? OnGoobResolve;

    private int _goobTransferId;

    private void GoobApplyTransfer(NanoChatMessage message, bool isOwnMessage)
    {
        GoobTransferButtons.Visible = false;
        if (message.GoobTransferAmount <= 0)
            return;

        _goobTransferId = message.GoobTransferId;
        var key = isOwnMessage ? "nano-chat-money-sent" : "nano-chat-money-received";
        var status = Loc.GetString($"nano-chat-money-status-{message.GoobTransferStatus.ToString().ToLowerInvariant()}");
        MessageText.SetMarkup(Loc.GetString(key, ("amount", message.GoobTransferAmount), ("status", status)));

        if (message.GoobTransferStatus != NanoChatTransferStatus.Pending)
            return;

        GoobTransferButtons.Visible = true;
        GoobAcceptButton.Visible = !isOwnMessage;
        GoobDeclineButton.Text = Loc.GetString(isOwnMessage ? "nano-chat-money-cancel" : "nano-chat-money-decline");
        GoobAcceptButton.OnPressed += _ => OnGoobResolve?.Invoke(_goobTransferId, true);
        GoobDeclineButton.OnPressed += _ => OnGoobResolve?.Invoke(_goobTransferId, false);
    }
}
