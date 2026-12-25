using Content.Goobstation.Shared.Cooking.Components;
using Content.Goobstation.Shared.Cooking.Prototypes;
using Content.Shared.Construction.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Placeable;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking;

public abstract partial class SharedCookingApplianceSystem : EntitySystem
{
    [Dependency] protected SharedAppearanceSystem Appearance = default!;
    [Dependency] protected CookingAudioSystem CookingAudio = default!;
    [Dependency] protected SharedContainerSystem Container = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] protected SharedPowerReceiverSystem Power = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    [Dependency] protected EntityQuery<ItemPlacerComponent> PlacerQuery;
    [Dependency] protected EntityQuery<ItemComponent> ItemQuery;

    private readonly List<EntityUid> _items = new();

    public IReadOnlyList<EntityUid> GetItems(Entity<CookingApplianceComponent> ent)
    {
        _items.Clear();
        if (ent.Comp.Container is { } id)
        {
            if (Container.TryGetContainer(ent, id, out var container))
                _items.AddRange(container.ContainedEntities);
        }
        else if (PlacerQuery.TryComp(ent, out var placer))
        {
            _items.AddRange(placer.PlacedEntities);
        }

        return _items;
    }

    public bool IsActive(Entity<CookingApplianceComponent> ent)
    {
        if (ent.Comp.Toggleable && !ent.Comp.Enabled)
            return false;

        if (ent.Comp.RequiresPower && !Power.IsPowered(ent.Owner))
            return false;

        var ev = new CookingApplianceActiveEvent();
        RaiseLocalEvent(ent, ref ev);
        return !ev.Cancelled;
    }

    public void SetEnabled(Entity<CookingApplianceComponent> ent, bool enabled, EntityUid? user = null)
    {
        if (ent.Comp.Enabled == enabled)
            return;

        ent.Comp.Enabled = enabled;
        Dirty(ent);
        Appearance.SetData(ent, CookingApplianceVisuals.State, enabled ? CookingApplianceState.On : CookingApplianceState.Off);
        CookingAudio.PlayReplacing(ref ent.Comp.ToggleStream, enabled ? ent.Comp.ToggleSound : ent.Comp.ToggleOffSound ?? ent.Comp.ToggleSound, ent, user);
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<CookingApplianceComponent> ent, ref MapInitEvent args)
    {
        if (!ent.Comp.Toggleable)
            ent.Comp.Enabled = true;

        Appearance.SetData(ent, CookingApplianceVisuals.State, CookingApplianceState.Off);
    }

    [SubscribeLocalEvent]
    private void OnActivate(Entity<CookingApplianceComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || !ent.Comp.Toggleable)
            return;

        SetEnabled(ent, !ent.Comp.Enabled, args.User);
        args.Handled = true;
    }

    [SubscribeLocalEvent(after: [typeof(AnchorableSystem)])]
    private void OnInteractUsing(Entity<CookingApplianceComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Container is not { } id || !Container.TryGetContainer(ent, id, out var container))
            return;

        if (!ItemQuery.HasComp(args.Used) || !_whitelist.CheckBoth(args.Used, ent.Comp.Blacklist, ent.Comp.Whitelist))
            return;

        args.Handled = true;
        if (container.ContainedEntities.Count >= ent.Comp.MaxItems)
        {
            Popup.PopupClient(Loc.GetString("cooking-appliance-full", ("appliance", ent)), ent, args.User);
            return;
        }

        if (_hands.TryDropIntoContainer(args.User, args.Used, container))
            CookingAudio.PlayReplacing(ref ent.Comp.ItemStream, ent.Comp.InsertSound, ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<CookingApplianceComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;
        if (ent.Comp.Toggleable)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString(ent.Comp.Enabled ? "cooking-appliance-turn-off" : "cooking-appliance-turn-on"),
                Act = () => SetEnabled(ent, !ent.Comp.Enabled, user),
                Priority = 1,
            });
        }

        if (ent.Comp.Container is not { } id || !Container.TryGetContainer(ent, id, out var container) || container.ContainedEntities.Count == 0)
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("cooking-appliance-eject"),
            Act = () =>
            {
                Container.EmptyContainer(container);
                CookingAudio.PlayReplacing(ref ent.Comp.ItemStream, ent.Comp.EjectSound, ent, user);
            },
            Priority = 2,
        });
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<CookingApplianceComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (ent.Comp.Toggleable)
            args.PushMarkup(Loc.GetString(ent.Comp.Enabled ? "cooking-appliance-examine-on" : "cooking-appliance-examine-off"));

        var items = GetItems(ent);
        if (items.Count > 0)
            args.PushMarkup(Loc.GetString("cooking-appliance-examine-contents", ("count", items.Count)));
    }

    [SubscribeLocalEvent]
    private void OnProgressExamined(Entity<CookingProgressComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || ent.Comp.Required <= TimeSpan.Zero || !ProtoMan.Resolve(ent.Comp.Method, out var method))
            return;

        if (ent.Comp.Recipe == null)
        {
            args.PushMarkup(Loc.GetString("cooking-progress-burning"));
            return;
        }

        var percent = (int) Math.Clamp(ent.Comp.Elapsed / ent.Comp.Required * 100, 0, 99);
        args.PushMarkup(Loc.GetString("cooking-progress-examine", ("method", Loc.GetString(method.Verb)), ("percent", percent)));
    }
}

[ByRefEvent]
public record struct CookingApplianceActiveEvent(bool Cancelled = false);

[ByRefEvent]
public readonly record struct CookingApplianceTickEvent(TimeSpan Interval, int Items);

[ByRefEvent]
public readonly record struct ApplianceItemCookedEvent(EntityUid Original, EntityUid Result, ProtoId<MealRecipePrototype>? Recipe);
