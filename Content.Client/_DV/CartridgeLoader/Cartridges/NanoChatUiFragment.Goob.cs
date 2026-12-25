using Content.Shared._DV.CartridgeLoader.Cartridges;

namespace Content.Client._DV.CartridgeLoader.Cartridges;

public sealed partial class NanoChatUiFragment
{
    private const int GoobMaxTransfer = 10000;

    private void GoobSetupMoney()
    {
        GoobMoneyInput.IsValid = text => text.Length == 0 || int.TryParse(text, out var value) && value >= 0 && value <= GoobMaxTransfer;
        GoobMoneyInput.OnTextChanged += args =>
            SendButton.Disabled = !int.TryParse(args.Text, out var value) || value <= 0 || _currentChat == null && _pendingChat == null;
        GoobMoneyInput.OnTextEntered += _ => SendMessage();
        GoobMoneyButton.OnToggled += args =>
        {
            GoobMoneyInput.Visible = args.Pressed;
            MessageInput.Visible = !args.Pressed;
            GoobMoneyInput.Clear();
            MessageInput.Clear();
            SendButton.Disabled = true;
        };
    }

    private bool GoobTrySendMoney()
    {
        if (!GoobMoneyButton.Pressed)
            return false;

        var activeChat = _pendingChat ?? _currentChat;
        if (activeChat != null && int.TryParse(GoobMoneyInput.Text, out var amount) && amount > 0)
            OnMessageSent?.Invoke(NanoChatUiMessageType.GoobSendMoney, activeChat, amount.ToString(), null);

        GoobMoneyInput.Clear();
        SendButton.Disabled = true;
        return true;
    }

    private void GoobSetupBubble(NanoChatMessageBubble bubble)
    {
        bubble.OnGoobResolve += (id, accept) =>
        {
            var type = accept ? NanoChatUiMessageType.GoobAcceptMoney : NanoChatUiMessageType.GoobDeclineMoney;
            OnMessageSent?.Invoke(type, _pendingChat ?? _currentChat, id.ToString(), null);
        };
    }
}
