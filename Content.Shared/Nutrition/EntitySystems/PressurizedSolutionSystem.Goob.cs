using Content.Shared.Examine;
using Content.Shared.Nutrition.Components;

namespace Content.Shared.Nutrition.EntitySystems;

public sealed partial class PressurizedSolutionSystem
{
    private const double ExamineFizziness = 0.3;

    [SubscribeLocalEvent]
    private void OnExamined(Entity<PressurizedSolutionComponent> entity, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange
            || !_openable.IsClosed(entity)
            || Fizziness((entity, entity.Comp)) < ExamineFizziness)
            return;

        args.PushMarkup(Loc.GetString("pressurized-solution-examine-fizzy"));
    }
}
