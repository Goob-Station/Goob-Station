using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Verbs;

namespace Content.Goobstation.Shared.Inflatable;

public sealed partial class InflatableSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IngestionSystem _ingestion = default!;

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<InflatableComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || !_hands.IsHolding(args.User, ent.Owner))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("inflatable-blow-verb"),
            Act = () => TryBlow(ent, user),
        });
    }

    public bool TryBlow(Entity<InflatableComponent> ent, EntityUid user)
    {
        if (!_ingestion.HasMouthAvailable(user, user))
            return false;

        var args = new DoAfterArgs(EntityManager, user, ent.Comp.BlowTime, new InflateDoAfterEvent(), ent, target: ent, used: ent)
        {
            BreakOnMove = true,
            BreakOnDropItem = true,
            NeedHand = true,
        };

        return _doAfter.TryStartDoAfter(args);
    }
}
