using Content.Goobstation.Server.Stains;
using Content.Goobstation.Shared.Washing;
using Content.Shared.Chemistry.Components;
using Content.Shared.Fluids.Components;
using Content.Shared.DoAfter;
using Content.Shared.Fluids;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;

namespace Content.Goobstation.Server.Washing;

public sealed partial class WashingSinkSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private StainSystem _stains = default!;

    [SubscribeLocalEvent]
    private void OnInteractHand(Entity<WashingSinkComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = StartWash(ent, args.User, ent.Comp.HandsDelay, new SinkWashHandsDoAfterEvent(), null, "sink-wash-hands-start");
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<WashingSinkComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !CanWashItem(args.Used))
            return;

        args.Handled = StartWash(ent, args.User, ent.Comp.ItemDelay, new SinkWashItemDoAfterEvent(), args.Used, "sink-wash-item-start");
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<WashingSinkComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("sink-wash-face-verb"),
            Act = () => StartWash(ent, user, ent.Comp.FaceDelay, new SinkWashFaceDoAfterEvent(), null, "sink-wash-face-start"),
        });
    }

    [SubscribeLocalEvent]
    private void OnWashHands(Entity<WashingSinkComponent> ent, ref SinkWashHandsDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        _stains.WashHands(args.User, 1f);
        Finish(ent, args.User, "sink-wash-hands-done");
    }

    [SubscribeLocalEvent]
    private void OnWashFace(Entity<WashingSinkComponent> ent, ref SinkWashFaceDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        _stains.WashFace(args.User, 1f);
        Finish(ent, args.User, "sink-wash-face-done");
    }

    [SubscribeLocalEvent]
    private void OnWashItem(Entity<WashingSinkComponent> ent, ref SinkWashItemDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } item)
            return;

        args.Handled = true;
        _stains.Wash(item, 1f);
        _stains.CleanForensics(item, true, false, false, true);
        _audio.PlayPvs(ent.Comp.WashSound, ent);
        _popup.PopupEntity(Loc.GetString("sink-wash-item-done", ("item", item)), args.User, args.User);
    }

    private bool CanWashItem(EntityUid item)
    {
        return !HasComp<RefillableSolutionComponent>(item)
            && !HasComp<DrainableSolutionComponent>(item)
            && !HasComp<SpillableComponent>(item)
            && !HasComp<AbsorbentComponent>(item)
            && !HasComp<SolutionTransferComponent>(item);
    }

    private bool StartWash(Entity<WashingSinkComponent> ent, EntityUid user, TimeSpan delay, DoAfterEvent ev, EntityUid? used, string message)
    {
        var args = new DoAfterArgs(EntityManager, user, delay, ev, ent, ent, used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DistanceThreshold = 1.5f,
        };

        if (!_doAfter.TryStartDoAfter(args))
            return false;

        _audio.PlayPvs(ent.Comp.WashSound, ent);
        if (used is { } item)
            _popup.PopupEntity(Loc.GetString(message, ("item", item)), user, user);
        else
            _popup.PopupEntity(Loc.GetString(message), user, user);

        return true;
    }

    private void Finish(Entity<WashingSinkComponent> ent, EntityUid user, string message)
    {
        _audio.PlayPvs(ent.Comp.WashSound, ent);
        _popup.PopupEntity(Loc.GetString(message), user, user);
        _popup.PopupEntity(Loc.GetString(message + "-others", ("user", Identity.Entity(user, EntityManager))),
            user,
            Filter.PvsExcept(user),
            true);
    }
}
