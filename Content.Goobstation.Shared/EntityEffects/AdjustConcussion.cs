using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.EntityEffects;

public sealed partial class AdjustConcussion : EntityEffectBase<AdjustConcussion>
{
    [DataField(required: true)]
    public float Amount;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString("entity-effect-guidebook-adjust-concussion", ("chance", Probability), ("heals", Amount < 0f));
    }
}
