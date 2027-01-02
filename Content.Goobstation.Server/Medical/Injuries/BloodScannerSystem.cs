using Content.Goobstation.Server.Medical.Blood;
using Content.Goobstation.Shared.Medical.Blood;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class BloodScannerSystem : EntitySystem
{
    [Dependency] private BloodTypeSystem _bloodType = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<BloodScannerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<BloodstreamComponent>(target))
            return;

        args.Handled = true;
        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new BloodScannerDoAfterEvent(), ent, target, ent)
        {
            BreakOnMove = true,
            NeedHand = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        _popup.PopupEntity(
            Loc.GetString("blood-scanner-start",
                ("user", Identity.Entity(args.User, EntityManager)),
                ("target", Identity.Entity(target, EntityManager))),
            target);
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<BloodScannerComponent> ent, ref BloodScannerDoAfterEvent args)
    {
        if (args.Handled || args.Target is not { } target || TerminatingOrDeleted(target))
            return;

        args.Handled = true;
        if (args.Cancelled)
        {
            TryTear(ent, args.User, target);
            return;
        }

        if (!TryComp<BloodstreamComponent>(target, out var blood))
            return;

        var lowOxygen = TryComp<BrainOxygenComponent>(target, out var brain) && brain.Level < DiagnosisSystem.LowBrainOxygen;
        var state = new BloodScannerState(
            Identity.Name(target, EntityManager),
            _bloodstream.GetBloodLevel(target),
            BloodTypes.GetName(_bloodType.GetBloodType(blood)),
            lowOxygen,
            GetReagents(target, blood));

        _audio.PlayPvs(ent.Comp.ScanSound, ent);
        _ui.SetUiState(ent.Owner, BloodScannerUiKey.Key, state);
        _ui.TryOpenUi(ent.Owner, BloodScannerUiKey.Key, args.User);
    }

    private void TryTear(Entity<BloodScannerComponent> ent, EntityUid user, EntityUid target)
    {
        if (!_random.Prob(ent.Comp.TearChance))
            return;

        _damageable.TryChangeDamage(
            target,
            ent.Comp.TearDamage,
            origin: user,
            targetPart: CompOrNull<TargetingComponent>(user)?.Target);

        _popup.PopupEntity(
            Loc.GetString("blood-scanner-tear", ("target", Identity.Entity(target, EntityManager))),
            target,
            PopupType.MediumCaution);
    }

    private List<ProtoId<ReagentPrototype>> GetReagents(EntityUid target, BloodstreamComponent blood)
    {
        var reagents = new List<ProtoId<ReagentPrototype>>();
        if (!_solution.TryGetSolution(target, blood.BloodSolutionName, out _, out var solution))
            return reagents;

        var ignored = new HashSet<string>();
        foreach (var reagent in blood.BloodReferenceSolution.Contents)
        {
            ignored.Add(reagent.Reagent.Prototype);
        }

        foreach (var reagent in solution.Contents)
        {
            if (reagent.Quantity > FixedPoint2.Zero && ignored.Add(reagent.Reagent.Prototype))
                reagents.Add(reagent.Reagent.Prototype);
        }

        return reagents;
    }
}
