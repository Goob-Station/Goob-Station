using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.EntityEffects;

public sealed partial class AdjustHeartRate : EntityEffectBase<AdjustHeartRate>
{
    [DataField]
    public float Amount;

    [DataField]
    public float? Cap;

    [DataField]
    public float? Floor;

    [DataField]
    public float RestartChance;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        if (RestartChance > 0f)
            return Loc.GetString("entity-effect-guidebook-restart-heart", ("chance", Probability), ("restart", RestartChance));

        var key = Amount > 0f ? "entity-effect-guidebook-raise-heart-rate" : "entity-effect-guidebook-lower-heart-rate";
        return Loc.GetString(key, ("chance", Probability), ("dangerous", Amount > 0f && Cap == null));
    }
}
