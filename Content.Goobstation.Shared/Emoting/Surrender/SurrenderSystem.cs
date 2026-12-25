using System.Linq;
using Content.Goobstation.Common.Cuffs;
using Content.Shared.Alert;
using Content.Shared.Cuffs.Components;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;

namespace Content.Goobstation.Shared.Emoting.Surrender;

public sealed partial class SurrenderSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public bool TrySurrender(EntityUid uid)
    {
        if (HasComp<SurrenderingComponent>(uid)
            || !_mobState.IsAlive(uid)
            || TryComp<CuffableComponent>(uid, out var cuffable) && cuffable.CuffedHandCount > 0)
            return false;

        foreach (var held in _hands.EnumerateHeld(uid).ToList())
        {
            _hands.TryDrop(uid, held, checkActionBlocker: false);
        }

        var comp = EnsureComp<SurrenderingComponent>(uid);
        _alerts.ShowAlert(uid, comp.Alert);
        return true;
    }

    public void StopSurrendering(Entity<SurrenderingComponent?> ent, bool popup = true)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        _alerts.ClearAlert(ent.Owner, ent.Comp.Alert);
        RemComp<SurrenderingComponent>(ent);

        if (popup)
            _popup.PopupClient(Loc.GetString("surrender-stop"), ent, ent);
    }

    [SubscribeLocalEvent]
    private void OnMoveInput(Entity<SurrenderingComponent> ent, ref MoveInputEvent args)
    {
        if (args.HasDirectionalMovement)
            StopSurrendering(ent.AsNullable());
    }

    [SubscribeLocalEvent]
    private void OnAlertClicked(Entity<SurrenderingComponent> ent, ref StopSurrenderingAlertEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        StopSurrendering(ent.AsNullable());
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<SurrenderingComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            StopSurrendering(ent.AsNullable(), false);
    }

    [SubscribeLocalEvent]
    private void OnCuffedStateChanged(Entity<SurrenderingComponent> ent, ref CuffedStateChangeEvent args)
    {
        if (TryComp<CuffableComponent>(ent, out var cuffable) && cuffable.CuffedHandCount > 0)
            StopSurrendering(ent.AsNullable(), false);
    }

    [SubscribeLocalEvent]
    private void OnBeingCuffed(Entity<SurrenderingComponent> ent, ref ModifyBeingCuffedDurationEvent args)
    {
        args.Duration = 0f;
    }

    [SubscribeLocalEvent]
    private void OnInteractionAttempt(Entity<SurrenderingComponent> ent, ref InteractionAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnUseAttempt(Entity<SurrenderingComponent> ent, ref UseAttemptEvent args)
    {
        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnPickupAttempt(Entity<SurrenderingComponent> ent, ref PickupAttemptEvent args)
    {
        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnAttackAttempt(Entity<SurrenderingComponent> ent, ref AttackAttemptEvent args)
    {
        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<SurrenderingComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("surrender-examine", ("target", Identity.Entity(ent, EntityManager))));
    }
}
