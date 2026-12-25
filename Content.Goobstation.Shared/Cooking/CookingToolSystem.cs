using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class CookingToolSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private MealRecipeSystem _recipes = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<CookingToolComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target
            || !_recipes.TryGetItemRecipe(ent.Comp.Method, target, out var recipe))
            return;

        var doAfter = new DoAfterArgs(EntityManager,
            args.User,
            recipe.Time * ent.Comp.SpeedMultiplier,
            new CookingToolDoAfterEvent { Recipe = recipe.ID },
            ent,
            target: target,
            used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        args.Handled = _doAfter.TryStartDoAfter(doAfter);
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<CookingToolComponent> ent, ref CookingToolDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;
        _audio.PlayPredicted(ent.Comp.Sound, target, args.User);

        if (_net.IsClient || !ProtoMan.Resolve(args.Recipe, out var recipe) || recipe.Result is not { } result)
            return;

        if (!_recipes.TryGetItemRecipe(ent.Comp.Method, target, out var current) || current.ID != recipe.ID)
            return;

        foreach (var spawned in _recipes.ReplaceItem(target, result, recipe.Count))
        {
            _recipes.ApplyQuality(spawned, recipe);
        }
    }
}
