using Content.Goobstation.Common.Chat;
using Content.Goobstation.Common.Medical;
using Content.Shared._EinsteinEngines.Language;
using Content.Shared._EinsteinEngines.Language.Systems;
using Content.Shared.Chat;
using Content.Shared.Speech;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    private bool TryRedirectChat(EntityUid source, string message, ICommonSession? player, bool emote = false)
    {
        var ev = new ChatRedirectEvent(player, message, emote);
        RaiseLocalEvent(source, ref ev);
        return ev.Handled;
    }

    private InGameICChatType RestrictSoftCritSpeech(EntityUid source, InGameICChatType desiredType, bool ignoreActionBlocker, out bool softCrit)
    {
        softCrit = !ignoreActionBlocker && HasComp<SoftCritComponent>(source);
        return softCrit && desiredType == InGameICChatType.Speak ? InGameICChatType.Whisper : desiredType;
    }

    private SpeechVerbPrototype GetSpeechVerbWithOverride(EntityUid source, string message)
    {
        var nameEv = new TransformSpeakerNameEvent(source, Name(source));
        RaiseLocalEvent(source, nameEv);

        if (nameEv.SpeechVerb != null && _prototypeManager.Resolve(nameEv.SpeechVerb, out var proto))
            return proto;

        return GetSpeechVerb(source, message);
    }

    private void SendAnnouncementMessage(Filter filter, string message, string sender, EntityUid source, Color? colorOverride)
    {
        var wrappedMessage = WrapAnnouncementMessage(sender, message);

        if (!_prototypeManager.TryIndex<LanguagePrototype>(SharedLanguageSystem.FallbackLanguagePrototype, out var language))
        {
            _chatManager.ChatMessageToManyFiltered(filter, ChatChannel.Radio, message, wrappedMessage, source, false, true, colorOverride);
            return;
        }

        var understood = Filter.Empty();
        var notUnderstood = Filter.Empty();
        foreach (var session in filter.Recipients)
        {
            if (session.AttachedEntity is { Valid: true } listener && !_language.CanUnderstand(listener, language.ID))
                notUnderstood.AddPlayer(session);
            else
                understood.AddPlayer(session);
        }

        _chatManager.ChatMessageToManyFiltered(understood, ChatChannel.Radio, message, wrappedMessage, source, false, true, colorOverride);

        if (notUnderstood.Count == 0)
            return;

        var obfuscated = _language.ObfuscateSpeech(message, language);
        _chatManager.ChatMessageToManyFiltered(notUnderstood, ChatChannel.Radio, obfuscated, WrapAnnouncementMessage(sender, obfuscated), source, false, false, colorOverride);
    }

    private string WrapAnnouncementMessage(string sender, string message)
    {
        return Loc.GetString("chat-manager-sender-announcement-wrap-message", ("sender", sender), ("message", FormattedMessage.EscapeText(message)));
    }
}
