using Content.Goobstation.Shared.Lavaland.Megafauna.Systems;
using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Lavaland.Megafauna.Conditions;

public sealed partial class ActionAvailableCondition : MegafaunaCondition
{
    [DataField(required: true)]
    public EntProtoId ActionId;

    public override bool EvaluateImplementation(MegafaunaCalculationBaseArgs args)
    {
        var entMan = args.EntityManager;
        var actionSys = entMan.System<SharedActionsSystem>();
        var megafaunaSys = entMan.System<MegafaunaSystem>();

        if (!actionSys.TryGetActionById(args.Entity, ActionId, out var action))
            return false;

        var ev = megafaunaSys.GetPerformEvent(args.Entity, action.Value.Owner);
        return actionSys.CanPerformAction(args.Entity, action.Value, ev);
    }
}
