using Content.Goobstation.Shared.Contamination;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.EntityEffects.Contamination;

public sealed partial class SiteInfectionChangeSystem : EntityEffectSystem<BodyComponent, SiteInfectionChange>
{
    [Dependency] private SharedBodySystem _body = default!;

    protected override void Effect(Entity<BodyComponent> entity, ref EntityEffectEvent<SiteInfectionChange> args)
    {
        var amount = args.Effect.Amount * args.Scale;
        foreach (var (_, _, infection) in _body.GetBodyChildrenWithComponent<SiteInfectionComponent>(entity.Owner, entity.Comp))
        {
            var floor = infection.Stage == SiteInfectionStage.Necrotic ? args.Effect.NecroticFloor : 0f;
            infection.Level = Math.Max(floor, infection.Level + amount);
        }
    }
}

public sealed partial class SiteInfectionChange : EntityEffectBase<SiteInfectionChange>
{
    [DataField]
    public float Amount = -1f;

    [DataField]
    public float NecroticFloor = 90f;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString("reagent-effect-guidebook-site-infection-change", ("chance", Probability), ("amount", Amount));
    }
}
