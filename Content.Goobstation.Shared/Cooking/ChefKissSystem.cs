using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class ChefKissSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private MealRecipeSystem _recipes = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    [Dependency] private EntityQuery<ChefKissComponent> _chefQuery;

    public static readonly ProtoId<ReagentPrototype> Love = "Love";
    private const float LoveAmount = 1f;

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<EdibleComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.Edible != IngestionSystem.Food
            || !_chefQuery.HasComp(args.User) || !_hands.IsHolding(args.User, ent.Owner) || HasLove(ent))
            return;

        var user = args.User;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("chef-kiss-verb"),
            Act = () => Kiss(ent, user),
        });
    }

    private void Kiss(Entity<EdibleComponent> ent, EntityUid user)
    {
        _popup.PopupPredicted(Loc.GetString("chef-kiss-self", ("food", ent)),
            Loc.GetString("chef-kiss-others", ("user", Identity.Entity(user, EntityManager)), ("food", ent)),
            ent,
            user);

        if (_net.IsClient || !_solution.EnsureSolutionEntity(ent.Owner, ent.Comp.Solution, out var soln))
            return;

        soln.Value.Comp.Solution.MaxVolume += LoveAmount;
        _solution.TryAddReagent(soln.Value, Love, LoveAmount);

        if (!TryComp<LoveFoodBuffComponent>(ent, out var love))
            return;

        _recipes.ApplyQuality(ent, 1, love.Buff);
        if (TryComp<FoodQualityComponent>(ent, out var quality))
        {
            quality.Buff = love.Buff;
            Dirty(ent, quality);
        }
    }

    private bool HasLove(Entity<EdibleComponent> ent)
    {
        return _solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out _, out var solution)
               && solution.GetTotalPrototypeQuantity(Love) > 0;
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<LoveFoodBuffComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || !TryComp<EdibleComponent>(ent, out var edible) || HasLove((ent, edible)))
            return;

        args.PushMarkup(Loc.GetString("chef-kiss-examine", ("food", ent)));
    }
}
