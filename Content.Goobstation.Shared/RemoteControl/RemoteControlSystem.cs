using Content.Shared.Actions;
using Content.Shared.Damage.Systems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Verbs;

namespace Content.Goobstation.Shared.RemoteControl;

/// <summary>
/// Lets an entity temporarily visit another one through a bound device.
/// </summary>
public sealed partial class RemoteControlSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    [SubscribeLocalEvent]
    private void OnControllableMapInit(Entity<RemoteControllableComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent.Owner, ref ent.Comp.ReturnActionEntity, ent.Comp.ReturnAction);
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnControllableShutdown(Entity<RemoteControllableComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ReturnActionEntity);
        TryStopControl(ent.AsNullable());

        if (!TryComp<RemoteControlDeviceComponent>(ent.Comp.Device, out var device)) return;

        device.BoundTo = null;
        Dirty(ent.Comp.Device.Value, device);
    }

    [SubscribeLocalEvent]
    private void OnBind(Entity<RemoteControllableComponent> ent, ref AfterInteractUsingEvent args)
    {
        if (args.Handled || !args.CanReach || ent.Comp.Device is not null) return;

        if (!TryComp<RemoteControlDeviceComponent>(args.Used, out var device) || device.BoundTo is not null) return;

        device.BoundTo = ent.Owner;
        ent.Comp.Device = args.Used;
        Dirty(args.Used, device);
        Dirty(ent);

        _popup.PopupClient(Loc.GetString(device.BoundPopup, ("target", Identity.Entity(ent, EntityManager))), args.User, args.User);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnUseInHand(Entity<RemoteControlDeviceComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled) return;

        args.Handled = true;

        if (!TryComp<RemoteControllableComponent>(ent.Comp.BoundTo, out var controllable))
        {
            _popup.PopupClient(Loc.GetString(ent.Comp.UnboundPopup), args.User, args.User);
            return;
        }

        if (!TryStartControl((ent.Comp.BoundTo.Value, controllable), args.User, ent.Owner))
        {
            _popup.PopupClient(Loc.GetString(ent.Comp.FailPopup), args.User, args.User);
        }
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<RemoteControlDeviceComponent> ent, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (args.Hands is null || !args.CanAccess || !args.CanInteract || ent.Comp.BoundTo is null) return;

        var user = args.User;
        args.Verbs.Add(new ActivationVerb
        {
            Text = Loc.GetString(ent.Comp.WipeVerb),
            Act = () => Unbind(ent, user),
        });
    }

    [SubscribeLocalEvent]
    private void OnDeviceShutdown(Entity<RemoteControlDeviceComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<RemoteControllableComponent>(ent.Comp.BoundTo, out var controllable)) return;

        TryStopControl((ent.Comp.BoundTo.Value, controllable));
        controllable.Device = null;
        Dirty(ent.Comp.BoundTo.Value, controllable);
    }

    [SubscribeLocalEvent]
    private void OnDeviceDropped(Entity<RemoteControlDeviceComponent> ent, ref DroppedEvent args)
    {
        if (!ent.Comp.BreakOnDrop || ent.Comp.BoundTo is null) return;

        TryStopControl(ent.Comp.BoundTo.Value);
    }

    [SubscribeLocalEvent]
    private void OnReturn(Entity<RemoteControllableComponent> ent, ref RemoteControlReturnEvent args)
    {
        if (args.Handled) return;

        args.Handled = TryStopControl(ent.AsNullable());
    }

    [SubscribeLocalEvent]
    private void OnUnvisited(Entity<RemoteControllableComponent> ent, ref MindUnvisitedMessage args)
    {
        if (ent.Comp.Controller is null) return;

        RemCompDeferred<RemoteControlUserComponent>(ent.Comp.Controller.Value);
        ent.Comp.Controller = null;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnControllableStateChanged(Entity<RemoteControllableComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive) return;

        TryStopControl(ent.AsNullable());
    }

    [SubscribeLocalEvent]
    private void OnUserStateChanged(Entity<RemoteControlUserComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive || ent.Comp.Controlled is null) return;

        TryStopControl(ent.Comp.Controlled.Value);
    }

    [SubscribeLocalEvent]
    private void OnUserDamaged(Entity<RemoteControlUserComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.DamageDelta is null || ent.Comp.Controlled is null) return;

        if (!TryComp<RemoteControlDeviceComponent>(ent.Comp.Device, out var device)) return;

        var total = args.DamageDelta.GetTotal();
        var controlled = ent.Comp.Controlled.Value;

        if (device.NotifyOnDamage && total >= device.NotifyThreshold)
        {
            _popup.PopupEntity(Loc.GetString(device.DamagedPopup), controlled, controlled, PopupType.MediumCaution);
        }

        if (device.BreakOnDamage && total >= device.BreakThreshold)
        {
            TryStopControl(controlled);
        }
    }

    [SubscribeLocalEvent]
    private void OnUserInteracted(Entity<RemoteControlUserComponent> ent, ref InteractionSuccessEvent args)
    {
        if (ent.Comp.Controlled is null || !TryComp<RemoteControlDeviceComponent>(ent.Comp.Device, out var device) || !device.NotifyOnInteract) return;

        _popup.PopupEntity(Loc.GetString(device.InteractedPopup), ent.Comp.Controlled.Value, ent.Comp.Controlled.Value, PopupType.MediumCaution);
    }

    [SubscribeLocalEvent]
    private void OnUserShutdown(Entity<RemoteControlUserComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Controlled is null) return;

        TryStopControl(ent.Comp.Controlled.Value);
    }

    public bool TryStartControl(Entity<RemoteControllableComponent> target, EntityUid user, EntityUid device)
    {
        if (target.Comp.Controller is not null || _mind.TryGetMind(target.Owner, out _, out _))
        {
            return false;
        }

        if (_mobState.IsIncapacitated(target.Owner))
        {
            return false;
        }

        if (!_mind.TryGetMind(user, out var mindId, out var mind) || mind.IsVisitingEntity)
        {
            return false;
        }

        var userComp = EnsureComp<RemoteControlUserComponent>(user);
        userComp.Controlled = target.Owner;
        userComp.Device = device;
        Dirty(user, userComp);

        target.Comp.Controller = user;
        Dirty(target);

        _mind.Visit(mindId, target.Owner, mind);
        return true;
    }

    public bool TryStopControl(Entity<RemoteControllableComponent?> target)
    {
        if (!Resolve(target, ref target.Comp, false) || target.Comp.Controller is null)
        {
            return false;
        }

        if (!_mind.TryGetMind(target.Comp.Controller.Value, out var mindId, out var mind) || mind.VisitingEntity != target.Owner)
        {
            return false;
        }

        _mind.UnVisit(mindId, mind);
        return true;
    }

    private void Unbind(Entity<RemoteControlDeviceComponent> ent, EntityUid user)
    {
        if (TryComp<RemoteControllableComponent>(ent.Comp.BoundTo, out var controllable))
        {
            TryStopControl((ent.Comp.BoundTo.Value, controllable));
            controllable.Device = null;
            Dirty(ent.Comp.BoundTo.Value, controllable);
        }

        ent.Comp.BoundTo = null;
        Dirty(ent);
        _popup.PopupClient(Loc.GetString(ent.Comp.WipedPopup), user, user);
    }
}
