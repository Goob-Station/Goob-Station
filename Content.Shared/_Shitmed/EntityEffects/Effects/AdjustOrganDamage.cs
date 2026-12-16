using System.Linq;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared._Shitmed.EntityEffects.Effects;

public sealed partial class AdjustOrganDamage : EntityEffectBase<AdjustOrganDamage>
{
    [DataField(required: true)]
    public FixedPoint2 Amount;

    /// <summary>
    /// Organ slot to adjust
    /// if null effects all organs
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;
    /// <summary>
    ///  if integrity is below this value adjustment will not be done
    /// </summary>
    [DataField]
    public FixedPoint2 MinIntegrity = FixedPoint2.Zero;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("reagent-effect-guidebook-adjust-organ-damage", ("amount", Amount));
}

public sealed class AdjustOrganDamageSystem : EntityEffectSystem<BodyComponent, AdjustOrganDamage>
{
    [Dependency] private readonly SharedBodySystem _body = default!;
    [Dependency] private readonly TraumaSystem _trauma = default!;
    [Dependency] private readonly EntityWhitelistSystem _whitelist = default!;

    protected override void Effect(Entity<BodyComponent> ent, ref EntityEffectEvent<AdjustOrganDamage> args)
    {
        var organs = _body.GetBodyOrgans(ent);
        var amount = args.Effect.Amount * args.Scale;

        foreach (var organ in organs)
        {
            if (!_whitelist.IsWhitelistPassOrNull( args.Effect.Whitelist, organ.Id) ||
                _whitelist.IsWhitelistPass(args.Effect.Blacklist, organ.Id))
                continue;

            if (args.Effect.MinIntegrity > organ.Component.OrganIntegrity)
                continue;

            foreach (var modifier in organ.Component.IntegrityModifiers)
            {
                _trauma.TryChangeOrganDamageModifier(organ.Id, amount, modifier.Key.Item2, modifier.Key.Item1);
            }
        }
    }
}
