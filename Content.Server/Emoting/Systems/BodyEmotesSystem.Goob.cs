using Content.Server.Emoting.Components;
using Content.Shared.Chat.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.Emoting.Systems;

public sealed partial class BodyEmotesSystem
{
    private static readonly ProtoId<EmoteSoundsPrototype> FallbackBodySounds = "GeneralBodyEmotes";

    private bool TryPlayBodySound(EntityUid uid, BodyEmotesComponent component, EmotePrototype emote)
    {
        if (_chat.TryPlayEmoteSound(uid, component.Sounds, emote))
            return true;

        return component.SoundsId != FallbackBodySounds
            && _proto.Resolve(FallbackBodySounds, out var fallback)
            && _chat.TryPlayEmoteSound(uid, fallback, emote);
    }
}
