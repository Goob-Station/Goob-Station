using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Client.Guidebook.Richtext;
using Content.Goobstation.Client.Guidebook;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Guidebook.Controls;

[UsedImplicitly]
public sealed partial class GuideMealGroupEmbed : BoxContainer, IDocumentTag
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IEntitySystemManager _systems = default!;

    public GuideMealGroupEmbed()
    {
        Orientation = LayoutOrientation.Vertical;
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Stop;
    }

    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        control = null;
        if (!args.TryGetValue("Group", out var group))
        {
            _log.GetSawmill("guide").Error("Meal group embed tag is missing group argument");
            return false;
        }

        args.TryGetValue("Method", out var method);
        var recipes = _systems.GetEntitySystem<MealGuideSystem>().All()
            .Where(r => r.Group == group && (method == null || r.Method.Id == method))
            .OrderBy(SortName);

        foreach (var recipe in recipes)
        {
            AddChild(new GuideMealEmbed(recipe));
        }

        control = this;
        return true;
    }

    private string SortName(MealGuideRecipe recipe)
    {
        if (recipe.Result is { } result && _proto.TryIndex(result, out var entity))
            return entity.Name;

        return recipe.Source.ID;
    }
}
