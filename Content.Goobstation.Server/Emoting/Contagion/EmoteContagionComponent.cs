using Content.Shared.Chat.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.Emoting.Contagion;

[RegisterComponent]
public sealed partial class EmoteContagionComponent : Component
{
    [ViewVariables]
    public Dictionary<ProtoId<EmotePrototype>, TimeSpan> ImmuneUntil = new();

    [ViewVariables]
    public List<(ProtoId<EmotePrototype> Emote, TimeSpan At)> Queued = new();
}
