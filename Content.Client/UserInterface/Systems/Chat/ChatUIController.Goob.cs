using Content.Shared.Chat;

namespace Content.Client.UserInterface.Systems.Chat;

public sealed partial class ChatUIController
{
    private ChatSelectChannel _extraChannels;

    public void SetExtraChannel(ChatSelectChannel channel, bool available)
    {
        var channels = available ? _extraChannels | channel : _extraChannels & ~channel;
        if (channels == _extraChannels)
            return;

        _extraChannels = channels;
        UpdateChannelPermissions();
    }

    private void AddExtraChannels()
    {
        FilterableChannels |= ChatChannel.Mentor;
        CanSendChannels |= _extraChannels;
    }
}
