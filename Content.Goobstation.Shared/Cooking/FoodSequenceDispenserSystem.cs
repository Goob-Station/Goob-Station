using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class FoodSequenceDispenserSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private FoodSequenceSystem _sequence = default!;
    [Dependency] private CookingAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<FoodSequenceDispenserComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;
        for (var i = 0; i < ent.Comp.Elements.Count; i++)
        {
            var index = i;
            args.Verbs.Add(new Verb
            {
                Text = ProtoMan.Index(ent.Comp.Elements[i].Entity).Name,
                Category = VerbCategory.SelectType,
                Disabled = ent.Comp.Selected == i,
                Act = () => Select(ent, index, user),
            });
        }

        foreach (var product in ent.Comp.Products)
        {
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("food-dispenser-make", ("item", ProtoMan.Index(product.Entity).Name)),
                Act = () => Dispense(ent, product, user),
            });
        }
    }

    private void Select(Entity<FoodSequenceDispenserComponent> ent, int index, EntityUid user)
    {
        ent.Comp.Selected = index;
        Dirty(ent);
        _popup.PopupClient(Loc.GetString("food-dispenser-selected", ("item", ProtoMan.Index(ent.Comp.Elements[index].Entity).Name)), ent, user);
    }

    private void Dispense(Entity<FoodSequenceDispenserComponent> ent, FoodDispenserEntry product, EntityUid user)
    {
        if (_net.IsClient)
            return;

        if (!TrySpend(ent, product.Cost))
        {
            _popup.PopupEntity(Loc.GetString("food-dispenser-missing"), ent, user);
            return;
        }

        var spawned = SpawnAtPosition(product.Entity, Transform(ent).Coordinates);
        _hands.PickupOrDrop(user, spawned);
        _audio.PlayReplacing(ref ent.Comp.SoundStream, ent.Comp.Sound, ent);
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<FoodSequenceDispenserComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<FoodSequenceStartPointComponent>(args.Used, out var start))
            return;

        args.Handled = true;
        if (ent.Comp.Selected < 0 || ent.Comp.Selected >= ent.Comp.Elements.Count)
        {
            _popup.PopupClient(Loc.GetString("food-dispenser-none-selected"), ent, args.User);
            return;
        }

        var element = ent.Comp.Elements[ent.Comp.Selected];
        if (!_sequence.CanAddElement((args.Used, start), element.Entity))
        {
            _popup.PopupClient(Loc.GetString("food-dispenser-cannot-add", ("target", args.Used)), ent, args.User);
            return;
        }

        if (_net.IsClient)
            return;

        if (!TrySpend(ent, element.Cost))
        {
            _popup.PopupEntity(Loc.GetString("food-dispenser-missing"), ent, args.User);
            return;
        }

        var spawned = SpawnAtPosition(element.Entity, Transform(ent).Coordinates);
        if (!_sequence.TryAddElement((args.Used, start), spawned, args.User))
        {
            QueueDel(spawned);
            return;
        }

        _audio.PlayReplacing(ref ent.Comp.SoundStream, ent.Comp.Sound, ent);
        if (ent.Comp.ComplexityPerElement <= 0 && ent.Comp.Buff == null)
            return;

        var quality = EnsureComp<FoodQualityComponent>(args.Used);
        quality.Complexity = Math.Min(quality.Complexity + ent.Comp.ComplexityPerElement, FoodBuffSystem.MaxStrength);
        quality.Buff = ent.Comp.Buff ?? quality.Buff;
        Dirty(args.Used, quality);
    }

    private bool TrySpend(Entity<FoodSequenceDispenserComponent> ent, Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> cost)
    {
        if (cost.Count == 0)
            return true;

        if (!_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var soln, out var solution))
            return false;

        foreach (var (reagent, amount) in cost)
        {
            if (solution.GetTotalPrototypeQuantity(reagent) < amount)
                return false;
        }

        foreach (var (reagent, amount) in cost)
        {
            _solution.RemoveReagent(soln.Value, reagent, amount);
        }

        return true;
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<FoodSequenceDispenserComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var selected = ent.Comp.Selected >= 0 && ent.Comp.Selected < ent.Comp.Elements.Count
            ? ProtoMan.Index(ent.Comp.Elements[ent.Comp.Selected].Entity).Name
            : Loc.GetString("food-dispenser-none");
        args.PushMarkup(Loc.GetString("food-dispenser-examine", ("item", selected)));
    }
}
