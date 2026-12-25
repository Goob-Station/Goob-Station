using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class CookingFuelSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<CookingFuelComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryGetFuelValue(ent.Comp, args.Used, out var value))
            return;

        args.Handled = true;
        if (ent.Comp.Fuel + value > ent.Comp.MaxFuel)
        {
            _popup.PopupClient(Loc.GetString("cooking-fuel-full", ("appliance", ent)), ent, args.User);
            return;
        }

        ent.Comp.Fuel += value;
        Dirty(ent);

        if (TryComp<StackComponent>(args.Used, out var stack) && stack.Count > 1)
            _stack.ReduceCount((args.Used, stack), 1);
        else
            QueueDel(args.Used);

        _audio.PlayPredicted(ent.Comp.FuelSound, ent, args.User);
        _popup.PopupClient(Loc.GetString("cooking-fuel-added", ("fuel", args.Used), ("appliance", ent)), ent, args.User);
    }

    private bool TryGetFuelValue(CookingFuelComponent comp, EntityUid used, out TimeSpan value)
    {
        if (TryComp<StackComponent>(used, out var stack) && comp.FuelStacks.TryGetValue(stack.StackTypeId, out value))
            return true;

        value = comp.FuelPerItem;
        return _whitelist.IsWhitelistPass(comp.FuelWhitelist, used);
    }

    [SubscribeLocalEvent]
    private void OnActiveCheck(Entity<CookingFuelComponent> ent, ref CookingApplianceActiveEvent args)
    {
        if (ent.Comp.Fuel <= TimeSpan.Zero)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnTick(Entity<CookingFuelComponent> ent, ref CookingApplianceTickEvent args)
    {
        ent.Comp.Fuel = ent.Comp.Fuel > args.Interval ? ent.Comp.Fuel - args.Interval : TimeSpan.Zero;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<CookingFuelComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("cooking-fuel-examine", ("seconds", (int) ent.Comp.Fuel.TotalSeconds)));
    }
}
