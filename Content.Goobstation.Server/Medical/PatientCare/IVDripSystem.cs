using Content.Goobstation.Server.Medical.Blood;
using Content.Goobstation.Shared.Medical.Blood;
using Content.Goobstation.Shared.Medical.PatientCare;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Labels.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.PatientCare;

public sealed partial class IVDripSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private BloodTypeSystem _bloodType = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private LabelSystem _label = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private readonly List<Entity<IVDripComponent, PatientLineComponent>> _drips = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _drips.Clear();
        var query = EntityQueryEnumerator<IVDripComponent, PatientLineComponent>();
        while (query.MoveNext(out var uid, out var drip, out var line))
        {
            _drips.Add((uid, drip, line));
        }

        foreach (var ent in _drips)
        {
            UpdateDrip((ent.Owner, ent.Comp1), ent.Comp2.Patient);
        }
    }

    private void UpdateDrip(Entity<IVDripComponent> ent, EntityUid? patient)
    {
        var flowing = patient is { } target && !TerminatingOrDeleted(target) && Transfer(ent, target);
        if (ent.Comp.Flowing && !flowing && patient != null)
        {
            _popup.PopupEntity(Loc.GetString("iv-drip-stopped"), ent);
            _audio.PlayPvs(ent.Comp.StopSound, ent);
        }

        ent.Comp.Flowing = flowing;
        UpdateVisuals(ent);
    }

    private bool Transfer(Entity<IVDripComponent> ent, EntityUid patient)
    {
        if (!TryGetBag(ent, out var bag, out var bagSolution)
            || !TryComp<BloodstreamComponent>(patient, out var blood)
            || !_solution.TryGetSolution(patient, blood.BloodSolutionName, out var bloodSolution, out _))
            return false;

        var rate = GetRate(ent.Comp);
        return ent.Comp.Drawing
            ? Draw((patient, blood), bloodSolution.Value, bag, bagSolution, rate, ent.Comp.MinDonorLevel)
            : Drip((patient, blood), bloodSolution.Value, bagSolution, rate);
    }

    private bool Drip(
        Entity<BloodstreamComponent> patient,
        Entity<SolutionComponent> bloodSolution,
        Entity<SolutionComponent> bagSolution,
        FixedPoint2 rate)
    {
        var contents = bagSolution.Comp.Solution;
        if (contents.Volume <= FixedPoint2.Zero
            || HoldsBloodFor(patient, contents) && _bloodstream.GetBloodLevel(patient.Owner) >= 1f)
            return false;

        var amount = FixedPoint2.Min(rate, bloodSolution.Comp.Solution.AvailableVolume);
        if (amount <= FixedPoint2.Zero)
            return false;

        var dose = _solution.SplitSolution(bagSolution, amount);
        if (_bloodstream.TryAddToBloodstream(patient.Owner, dose))
            return true;

        _solution.TryAddSolution(bagSolution, dose);
        return false;
    }

    private bool HoldsBloodFor(Entity<BloodstreamComponent> patient, Solution contents)
    {
        foreach (var blood in patient.Comp.BloodReferenceSolution.Contents)
        {
            foreach (var reagent in contents.Contents)
            {
                if (reagent.Reagent.Prototype == blood.Reagent.Prototype)
                    return true;
            }
        }

        return false;
    }

    private bool Draw(
        Entity<BloodstreamComponent> donor,
        Entity<SolutionComponent> bloodSolution,
        EntityUid bag,
        Entity<SolutionComponent> bagSolution,
        FixedPoint2 rate,
        float minLevel)
    {
        var contents = bagSolution.Comp.Solution;
        var amount = FixedPoint2.Min(rate, contents.AvailableVolume);
        if (amount <= FixedPoint2.Zero || _bloodstream.GetBloodLevel(donor.Owner) <= minLevel)
            return false;

        var wasEmpty = contents.Volume <= FixedPoint2.Zero;
        var drawn = _solution.SplitSolution(bloodSolution, amount);
        if (drawn.Volume <= FixedPoint2.Zero)
            return false;

        if (!_solution.TryAddSolution(bagSolution, drawn))
        {
            _solution.TryAddSolution(bloodSolution, drawn);
            return false;
        }

        if (wasEmpty)
            _label.Label(bag, BloodTypes.GetName(_bloodType.GetBloodType(donor.Comp)));

        return true;
    }

    private bool TryGetBag(Entity<IVDripComponent> ent, out EntityUid bag, out Entity<SolutionComponent> solution)
    {
        bag = default;
        solution = default;
        if (_slots.GetItemOrNull(ent, ent.Comp.BagSlot) is not { } item
            || !TryComp<IVBagComponent>(item, out var comp)
            || !_solution.TryGetSolution(item, comp.Solution, out var found, out _))
            return false;

        bag = item;
        solution = found.Value;
        return true;
    }

    private static FixedPoint2 GetRate(IVDripComponent comp)
    {
        return comp.Rates.Count == 0
            ? FixedPoint2.New(1)
            : comp.Rates[Math.Clamp(comp.RateIndex, 0, comp.Rates.Count - 1)];
    }

    private void UpdateVisuals(Entity<IVDripComponent> ent)
    {
        var light = IVDripLight.Stopped;
        if (ent.Comp.Flowing)
            light = ent.Comp.Drawing ? IVDripLight.Drawing : IVDripLight.Dripping;

        _appearance.SetData(ent, IVDripVisuals.Light, light);

        if (!TryGetBag(ent, out _, out var solution))
        {
            _appearance.SetData(ent, IVDripVisuals.Bag, false);
            _appearance.SetData(ent, IVDripVisuals.Fill, 0f);
            _appearance.SetData(ent, PatientLineVisuals.Fluid, Color.Transparent);
            return;
        }

        var contents = solution.Comp.Solution;
        _appearance.SetData(ent, IVDripVisuals.Bag, true);
        var color = contents.GetColor(_prototype);
        _appearance.SetData(ent, IVDripVisuals.Color, color);
        _appearance.SetData(ent, PatientLineVisuals.Fluid, ent.Comp.Flowing ? color : Color.Transparent);
        _appearance.SetData(ent, IVDripVisuals.Fill, contents.FillFraction);
    }

    [SubscribeLocalEvent]
    private void OnInserted(Entity<IVDripComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.BagSlot)
            UpdateVisuals(ent);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<IVDripComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.BagSlot && !TerminatingOrDeleted(ent))
            UpdateVisuals(ent);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<IVDripComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString(ent.Comp.Drawing ? "iv-drip-verb-drip" : "iv-drip-verb-draw"),
            Act = () =>
            {
                ent.Comp.Drawing = !ent.Comp.Drawing;
                _popup.PopupEntity(Loc.GetString(ent.Comp.Drawing ? "iv-drip-set-draw" : "iv-drip-set-drip"), ent, user);
            },
        });

        if (ent.Comp.Rates.Count < 2)
            return;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("iv-drip-verb-rate"),
            Act = () =>
            {
                ent.Comp.RateIndex = (ent.Comp.RateIndex + 1) % ent.Comp.Rates.Count;
                _popup.PopupEntity(Loc.GetString("iv-drip-set-rate", ("rate", GetRate(ent.Comp).ToString())), ent, user);
            },
        });
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<IVDripComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString(
            ent.Comp.Drawing ? "iv-drip-examine-draw" : "iv-drip-examine-drip",
            ("rate", GetRate(ent.Comp).ToString())));

        if (TryGetBag(ent, out _, out var solution))
            args.PushMarkup(Loc.GetString("iv-drip-examine-bag", ("volume", solution.Comp.Solution.Volume.ToString())));
    }
}
