using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class PenlightSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<PenlightComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<MobStateComponent>(target))
            return;

        args.Handled = true;
        if (_inventory.TryGetSlotEntity(target, "eyes", out var cover))
        {
            _popup.PopupEntity(Loc.GetString("penlight-eyes-covered", ("item", cover.Value)), target, args.User);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new PenlightDoAfterEvent(), ent, target, ent)
        {
            BreakOnMove = true,
            NeedHand = true,
        });
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<PenlightComponent> ent, ref PenlightDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;
        _popup.PopupEntity(
            Loc.GetString($"penlight-pupils-{GetPupils(ent.Comp, target)}", ("target", Identity.Entity(target, EntityManager))),
            target,
            args.User,
            PopupType.Medium);
    }

    private string GetPupils(PenlightComponent comp, EntityUid target)
    {
        if (_mobState.IsDead(target))
            return "fixed";

        if (TryComp<BrainOxygenComponent>(target, out var brain) && brain.Level < DiagnosisSystem.LowBrainOxygen)
            return "sluggish";

        if (HasComp<ConcussedComponent>(target))
            return "uneven";

        if (!TryComp<BloodstreamComponent>(target, out var blood)
            || !_solution.TryGetSolution(target, blood.BloodSolutionName, out _, out var solution))
            return "normal";

        if (HasAny(solution, comp.Constricting))
            return "constricted";

        return HasAny(solution, comp.Dilating) ? "dilated" : "normal";
    }

    private static bool HasAny(Solution solution, List<ProtoId<ReagentPrototype>> reagents)
    {
        foreach (var reagent in reagents)
        {
            if (solution.GetTotalPrototypeQuantity(reagent) > FixedPoint2.Zero)
                return true;
        }

        return false;
    }
}
