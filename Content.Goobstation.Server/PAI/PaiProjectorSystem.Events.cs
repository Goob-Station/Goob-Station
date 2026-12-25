using Content.Goobstation.Shared.PAI;
using Content.Server.PAI;
using Content.Server.Radio;
using Content.Shared.Chat;
using Content.Shared.Damage.Events;
using Content.Shared.Damage.Systems;
using Content.Shared.Emp;
using Content.Shared.Kitchen;
using Content.Shared.Mind.Components;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Goobstation.Server.PAI;

public sealed partial class PaiProjectorSystem
{
    [Dependency] private INetManager _net = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<PaiProjectorComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.HealthUpdated = _timing.CurTime;
        _actions.AddAction(ent, ref ent.Comp.ToggleActionEntity, ent.Comp.ToggleAction);
        _actions.AddAction(ent, ref ent.Comp.ChassisActionEntity, ent.Comp.ChassisAction);
        _actions.AddAction(ent, ref ent.Comp.DirectivesActionEntity, ent.Comp.DirectivesAction);
    }

    [SubscribeLocalEvent]
    private void OnTerminating(Entity<PaiProjectorComponent> ent, ref EntityTerminatingEvent args)
    {
        Recall(ent);
    }

    [SubscribeLocalEvent(after: [typeof(PAISystem)])]
    private void OnMindRemoved(Entity<PaiProjectorComponent> ent, ref MindRemovedMessage args)
    {
        Recall(ent);
        ResetSoftware(ent);
    }

    [SubscribeLocalEvent]
    private void OnMicrowaved(Entity<PaiProjectorComponent> ent, ref BeingMicrowavedEvent args)
    {
        Recall(ent, true);
    }

    [SubscribeLocalEvent]
    private void OnCardEmp(Entity<PaiProjectorComponent> ent, ref EmpPulseEvent args)
    {
        args.Affected = true;
        Disrupt(ent);
    }

    [SubscribeLocalEvent]
    private void OnToggle(Entity<PaiProjectorComponent> ent, ref PaiToggleHoloformActionEvent args)
    {
        if (ent.Comp.Hologram != null)
            Recall(ent);
        else
            TryProject(ent);
    }

    [SubscribeLocalEvent]
    private void OnRadioReceive(Entity<PaiProjectorComponent> ent, ref RadioReceiveEvent args)
    {
        if (ent.Comp.Hologram is not { } hologram || !TryComp<ActorComponent>(hologram, out var actor))
            return;

        var message = _language.CanUnderstand(hologram, args.Language.ID)
            ? args.OriginalChatMsg
            : args.LanguageObfuscatedChatMsg;

        _net.ServerSendMessage(new MsgChatMessage { Message = message }, actor.PlayerSession.Channel);
    }

    [SubscribeLocalEvent]
    private void OnUnvisited(Entity<PaiHologramComponent> ent, ref MindUnvisitedMessage args)
    {
        if (TryGetProjector(ent, out var projector))
            Recall(projector);
    }

    [SubscribeLocalEvent]
    private void OnHologramEmp(Entity<PaiHologramComponent> ent, ref EmpPulseEvent args)
    {
        if (!TryGetProjector(ent, out var projector))
            return;

        args.Affected = true;
        Disrupt(projector);
    }

    [SubscribeLocalEvent]
    private void OnStaminaDamage(Entity<PaiHologramComponent> ent, ref BeforeStaminaDamageEvent args)
    {
        if (args.Source == null)
            return;

        args.Cancelled = true;

        if (TryGetProjector(ent, out var projector) && args.Value >= projector.Comp.DisruptStaminaThreshold)
            Disrupt(projector);
    }

    [SubscribeLocalEvent]
    private void OnDamaged(Entity<PaiHologramComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.DamageDelta == null || !TryGetProjector(ent, out var projector))
            return;

        UpdateHealth(projector);
        projector.Comp.Health -= args.DamageDelta.GetTotal().Float();
        ent.Comp.LastHit = _timing.CurTime;
        Dirty(ent);

        if (projector.Comp.Health > 0f)
        {
            var percent = (int) MathF.Ceiling(projector.Comp.Health / projector.Comp.MaxHealth * 100f);
            _popup.PopupEntity(Loc.GetString("pai-holoform-damaged", ("percent", percent)), ent, ent, PopupType.SmallCaution);
            return;
        }

        projector.Comp.Health = 0f;
        projector.Comp.Broken = true;
        Disrupt(projector);
    }

    [SubscribeLocalEvent]
    private void OnOpenUi(Entity<PaiHologramComponent> ent, ref OpenUiActionEvent args)
    {
        if (args.Handled || args.Key == null || ent.Comp.Card is not { } card)
            return;

        args.Handled = _ui.TryToggleUi(card, args.Key, args.Performer);
    }

    private void Disrupt(Entity<PaiProjectorComponent> ent)
    {
        if (ent.Comp.Hologram != null)
        {
            Recall(ent, true);
            _popup.PopupEntity(Loc.GetString("pai-holoform-disrupted"), ent, ent, PopupType.MediumCaution);
            return;
        }

        SetToggleCooldown(ent, ent.Comp.DisruptCooldown);
    }

    private bool TryGetProjector(Entity<PaiHologramComponent> ent, out Entity<PaiProjectorComponent> projector)
    {
        projector = default;
        if (ent.Comp.Card is not { } card
            || !TryComp<PaiProjectorComponent>(card, out var comp)
            || comp.Hologram != ent.Owner)
            return false;

        projector = (card, comp);
        return true;
    }
}
