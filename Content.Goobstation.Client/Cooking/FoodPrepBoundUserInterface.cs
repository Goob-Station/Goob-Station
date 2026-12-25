using Content.Client.UserInterface.Controls;
using Content.Goobstation.Shared.Cooking;
using Content.Goobstation.Shared.Cooking.Components;
using Content.Goobstation.Shared.Cooking.Prototypes;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Cooking;

public sealed partial class FoodPrepBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private SimpleRadialMenu? _menu;
    private readonly List<MealRecipePrototype> _found = new();

    protected override void Open()
    {
        base.Open();

        if (_player.LocalEntity is not { } user || !EntMan.TryGetComponent<FoodPrepSurfaceComponent>(Owner, out var surface))
        {
            Close();
            return;
        }

        EntMan.System<FoodPrepSystem>().GetMakeable((Owner, surface), user, _found);
        if (_found.Count == 0)
        {
            Close();
            return;
        }

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.Track(Owner);
        _menu.SetButtons(CreateButtons());
        _menu.OpenOverMouseScreenPosition();
    }

    private IEnumerable<RadialMenuOptionBase> CreateButtons()
    {
        var options = new List<RadialMenuOptionBase>();
        foreach (var recipe in _found)
        {
            var name = recipe.Result is { } result && _proto.TryIndex(result, out var proto)
                ? proto.Name
                : recipe.ID;

            options.Add(new RadialMenuActionOption<ProtoId<MealRecipePrototype>>(Select, recipe.ID)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(recipe.Result),
                ToolTip = recipe.Count > 1 ? Loc.GetString("guidebook-meal-result-count", ("name", name), ("count", recipe.Count)) : name,
            });
        }

        return options;
    }

    private void Select(ProtoId<MealRecipePrototype> recipe)
    {
        SendPredictedMessage(new FoodPrepSelectMessage(recipe));
        Close();
    }
}
