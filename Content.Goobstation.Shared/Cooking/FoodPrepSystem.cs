using System.Numerics;
using Content.Goobstation.Shared.Cooking.Components;
using Content.Goobstation.Shared.Cooking.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class FoodPrepSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MealRecipeSystem _recipes = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    [Dependency] private EntityQuery<ItemComponent> _itemQuery;

    private readonly MealRecipePlan _plan = new();
    private readonly HashSet<EntityUid> _intersecting = new();
    private readonly List<EntityUid> _items = new();
    private readonly List<EntityUid> _tools = new();
    private readonly List<MealRecipePrototype> _found = new();

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<FoodPrepSurfaceComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || _container.IsEntityInContainer(ent))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("food-prep-verb"),
            Act = () => TryOpenMenu(ent, user),
        });
    }

    public bool TryOpenMenu(Entity<FoodPrepSurfaceComponent> ent, EntityUid user)
    {
        GetMakeable(ent, user, _found);
        if (_found.Count == 0)
        {
            _popup.PopupClient(Loc.GetString("food-prep-nothing"), ent, user);
            return false;
        }

        return _ui.TryOpenUi(ent.Owner, FoodPrepUiKey.Key, user, predicted: _net.IsClient);
    }

    public void GetMakeable(Entity<FoodPrepSurfaceComponent> ent, EntityUid user, List<MealRecipePrototype> found)
    {
        Collect(ent, user);
        _recipes.FindAllRecipes(ent.Comp.Method, _items, _tools, found, includeSecret: true);
    }

    [SubscribeLocalEvent]
    private void OnAfterInteractUsing(Entity<FoodPrepSurfaceComponent> ent, ref AfterInteractUsingEvent args)
    {
        if (args.Handled || !args.CanReach || args.Used == ent.Owner
            || _container.IsEntityInContainer(ent) || !_itemQuery.HasComp(args.Used))
            return;

        if (!_hands.TryDrop(args.User, args.Used))
            return;

        var board = _transform.GetMapCoordinates(ent);
        var click = _transform.ToMapCoordinates(args.ClickLocation);
        var spread = ent.Comp.PlaceSpread;
        var offset = Vector2.Clamp(click.Position - board.Position, new Vector2(-spread), new Vector2(spread));
        _transform.SetMapCoordinates(args.Used, new MapCoordinates(board.Position + offset, board.MapId));
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnSelect(Entity<FoodPrepSurfaceComponent> ent, ref FoodPrepSelectMessage args)
    {
        var user = args.Actor;
        if (!ProtoMan.Resolve(args.Recipe, out var recipe) || recipe.Method != ent.Comp.Method)
            return;

        Collect(ent, user);
        if (!_recipes.TryMatch(recipe, _items, _tools, _plan))
        {
            _popup.PopupClient(Loc.GetString("food-prep-missing"), ent, user);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager,
            user,
            recipe.Time * ent.Comp.SpeedMultiplier,
            new FoodPrepDoAfterEvent { Recipe = recipe.ID },
            ent,
            target: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        if (recipe.Result is { } result)
            _popup.PopupClient(Loc.GetString("food-prep-start", ("result", ProtoMan.Index(result).Name)), ent, user);
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<FoodPrepSurfaceComponent> ent, ref FoodPrepDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        if (_net.IsClient || !ProtoMan.Resolve(args.Recipe, out var recipe))
            return;

        Collect(ent, args.User);
        if (!_recipes.TryMatch(recipe, _items, _tools, _plan))
        {
            _popup.PopupEntity(Loc.GetString("food-prep-missing"), ent, args.User);
            return;
        }

        _recipes.Consume(_plan);
        foreach (var result in _recipes.SpawnResults(recipe, Transform(ent).Coordinates))
        {
            var ev = new MealPreparedEvent(args.User, result, recipe.ID);
            RaiseLocalEvent(args.User, ref ev);
            _popup.PopupEntity(Loc.GetString("food-prep-done", ("result", result)), ent, args.User);
        }

        _audio.PlayPvs(ent.Comp.Sound, ent);
    }

    private void Collect(Entity<FoodPrepSurfaceComponent> ent, EntityUid user)
    {
        _items.Clear();
        _tools.Clear();
        _tools.AddRange(_hands.EnumerateHeld(user));

        if (_container.IsEntityInContainer(ent))
            return;

        _intersecting.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _intersecting, LookupFlags.Dynamic | LookupFlags.Sundries);
        foreach (var uid in _intersecting)
        {
            if (uid == ent.Owner || !_itemQuery.HasComp(uid) || _container.IsEntityInContainer(uid)
                || !_interaction.InRangeUnobstructed(ent.Owner, uid, ent.Comp.Range + 0.5f))
                continue;

            _items.Add(uid);
        }

        _items.Sort();
        _items.AddRange(_tools);
    }
}
