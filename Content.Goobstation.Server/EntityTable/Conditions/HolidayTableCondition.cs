using System.Linq;
using Content.Server.Holiday;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.GameTicking;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityTable.Conditions;

/// <summary>
/// Condition that passes only if the current round time falls between the minimum and maximum time values.
/// </summary>
public sealed partial class HolidayTableCondition : EntityTableCondition
{
    [DataField]
    public List<ProtoId<HolidayPrototype>> Holidays = [];

    protected override bool EvaluateImplementation(EntityTableSelector root,
        IEntityManager entMan,
        IPrototypeManager proto,
        EntityTableContext ctx)
    {
        var holidaySys = entMan.System<HolidaySystem>();

        foreach (var holiday in Holidays)
        {
            if (holidaySys.IsCurrentlyHoliday(holiday.Id))
                return true;
        }

        return false;
    }
}
