using Content.Shared.Chat.Prototypes;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Emoting.Contagion;

public sealed partial class SpreadEmote : EntityEffectBase<SpreadEmote>
{
    [DataField(required: true)]
    public ProtoId<EmotePrototype> Emote;

    [DataField]
    public float Range = 5f;

    [DataField]
    public float MindlessRange = 2f;

    [DataField]
    public float BaseChance = 0.2f;

    [DataField]
    public float ChanceDecayPerTile = 0.04f;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(15);

    [DataField]
    public TimeSpan MinDelayPerTile = TimeSpan.FromSeconds(0.2);

    [DataField]
    public TimeSpan MaxDelayPerTile = TimeSpan.FromSeconds(0.7);

    [DataField]
    public bool RequireVisibleMouth = true;
}
