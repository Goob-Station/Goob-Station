using Content.Goobstation.Server.Wraith.GameTicking;
using Content.Goobstation.Shared.Wraith.Components;
using Content.Goobstation.Shared.Wraith.Events;
using Content.Goobstation.Shared.Wraith.WraithPoints;
using Content.Server.Actions;
using Content.Server.Chat.Systems;
using Content.Server.Mind;
using Content.Shared._White.RadialSelector;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Popups;
using Content.Shared.Prototypes;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.Wraith;

/// <summary>
/// This handles evolving into a higher form with Wraith.
/// </summary>
public sealed partial class WraithEvolveSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private TransformSystem _transformSystem = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedPopupSystem _popups = default!;
    [Dependency] private ISharedAdminLogManager _admin = default!;
    [Dependency] private WraithEvolveRuleSystem _wraithEvolveRule = default!;
    [Dependency] private WraithPointsSystem _wraithPoints = default!;
    [Dependency] private ChatSystem _chat = default!;
    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EvolveComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<EvolveComponent, ComponentShutdown>(OnShutdown);

        SubscribeLocalEvent<EvolveComponent, WraithEvolveEvent>(OnWraithEvolve);
        SubscribeLocalEvent<EvolveComponent, RadialSelectorSelectedMessage>(OnWraithEvolveRecieved);

        SubscribeLocalEvent<AbsorbCorpseComponent, WraithEvolveAttemptEvent>(OnWraithEvolveAttempt);
    }

    private void OnMapInit(Entity<EvolveComponent> ent, ref MapInitEvent args) =>
        _actions.AddAction(ent.Owner, ref ent.Comp.ActionEnt, ent.Comp.ActionId);

    private void OnShutdown(Entity<EvolveComponent> ent, ref ComponentShutdown args) =>
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEnt);

    private void OnWraithEvolve(Entity<EvolveComponent> ent, ref WraithEvolveEvent args)
    {
        var ev = new WraithEvolveAttemptEvent(ent.Comp.CorpsesRequired);
        RaiseLocalEvent(ent, ref ev);

        if (ev.Cancelled)
            return;

        _ui.TryToggleUi(ent.Owner, RadialSelectorUiKey.Key, ent.Owner);
        _ui.SetUiState(ent.Owner, RadialSelectorUiKey.Key, new TrackedRadialSelectorState(ent.Comp.AvailableEvolutions));

        args.Handled = true;
    }

    private void OnWraithEvolveRecieved(Entity<EvolveComponent> ent, ref RadialSelectorSelectedMessage args)
    {
        Evolve(ent, args.SelectedItem);

        _ui.CloseUi(ent.Owner, RadialSelectorUiKey.Key, args.Actor);
    }

    private void Evolve(Entity<EvolveComponent> ent, string? evolve)
    {
        var uid = ent.Owner;
        if (evolve == null
            || !_proto.TryIndex(evolve, out var evolvePrototype)
            || !evolvePrototype.HasComponent<WraithComponent>()
            || !_mind.TryGetMind(uid, out var mindUid, out var mind))
            return;

        // Preserve progression before the new form initializes its components
        var currentWp = _wraithPoints.GetCurrentWp(uid);
        var passiveWpRate = _wraithPoints.GetCurrentWpRate(uid);

        // Haunt's generation bonus is temporary, so do not transfer it
        if (TryComp<HauntComponent>(uid, out var haunt))
            passiveWpRate -= haunt.HauntWpRegenApplied;

        var coordinates = _transformSystem.GetMoverCoordinates(uid);
        var newForm = SpawnAtPosition(evolve, coordinates);

        var meta = MetaData(uid);
        _meta.SetEntityName(newForm, meta.EntityName);

        _mind.TransferTo(mindUid, newForm, mind: mind);
        _mind.UnVisit(mindUid, mind);

        // Uncomment for massive nerf to evolved Wraith
        //_wraithEvolveRule.SpawnERTChaplain();

        CopyComps(uid, newForm);

        // Uncomment to give crew more time to prepare for evolved wraith
        //AnnounceEvolution(ent, newForm, evolve);

        // Restore progression after the new form has initialized
        if (HasComp<WraithPointsComponent>(newForm))
            _wraithPoints.ChangeWraithPoints(currentWp, newForm);

        if (HasComp<PassiveWraithPointsComponent>(newForm))
            _wraithPoints.SetWpRate(passiveWpRate, newForm);

        _admin.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(ent.Owner)} evolved to {ToPrettyString(newForm)} as a Wraith");

        RemComp<EvolveComponent>(newForm);
        Del(uid);
    }

    private void AnnounceEvolution(Entity<EvolveComponent> ent, EntityUid newForm, EntProtoId evolve)
    {
        if (!ent.Comp.Announcements.TryGetValue(evolve, out var message))
        {
            return;
        }

        _chat.DispatchGlobalAnnouncement(Loc.GetString(message), Name(newForm), true, ent.Comp.AnnouncementSound, ent.Comp.AnnouncementColor);
    }

    private static bool IsAvailableEvolution(List<RadialSelectorEntry> entries, string evolve)
    {
        foreach (var entry in entries)
        {
            if (entry.Prototype == evolve)
                return true;

            if (entry.Category != null && IsAvailableEvolution(entry.Category.Entries, evolve))
                return true;
        }

        return false;
    }

    private void OnWraithEvolveAttempt(Entity<AbsorbCorpseComponent> ent, ref WraithEvolveAttemptEvent args)
    {
        if (ent.Comp.CorpsesAbsorbed < args.CorpsesRequired)
        {
            _popups.PopupEntity(Loc.GetString("wraith-evolve-not-enough", ("corpseCount", args.CorpsesRequired)), ent.Owner, ent.Owner);
            args.Cancelled = true;
        }
    }
}
