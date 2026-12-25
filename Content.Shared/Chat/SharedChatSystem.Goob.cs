using Content.Shared.Chat.Prototypes;
using Content.Shared.EntityEffects;

namespace Content.Shared.Chat;

public abstract partial class SharedChatSystem
{
    [Dependency] private SharedEntityEffectsSystem _entityEffects = default!;

    private void ApplyEmoteEffects(EntityUid uid, EmotePrototype proto)
    {
        if (proto.Effects is { Length: > 0 } effects)
            _entityEffects.ApplyEffects(uid, effects, user: uid);
    }
}
