using Content.Goobstation.Common.Emoting;
using Content.Shared.Body.Components;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.CheckPulse;

public sealed partial class CheckPulseSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly TimeSpan CheckDuration = TimeSpan.FromSeconds(1.5);
    private static readonly SpriteSpecifier PulseIcon =
        new SpriteSpecifier.Rsi(new ResPath("/Textures/_Goobstation/Interface/Emotes/emote_menu.rsi"), "check-pulse");

    [SubscribeLocalEvent]
    private void OnGetInteractions(Entity<BloodstreamComponent> ent, ref GetEmoteInteractionsEvent args)
    {
        if (!args.CanAccess || !args.CanInteract || !args.HasHands || args.User == args.Target)
            return;

        if (!HasComp<MobStateComponent>(ent))
            return;

        var user = args.User;
        args.Interactions.Add(new EmoteInteraction
        {
            Id = "check-pulse",
            Name = Loc.GetString("check-pulse-interaction"),
            Icon = PulseIcon,
            Priority = 5,
            Act = () => StartCheck(user, ent),
        });
    }

    private void StartCheck(EntityUid user, EntityUid target)
    {
        var doAfter = new DoAfterArgs(EntityManager, user, CheckDuration, new CheckPulseDoAfterEvent(), target, target)
        {
            BreakOnMove = true,
            NeedHand = true,
            BlockDuplicate = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        _popup.PopupClient(Loc.GetString("check-pulse-start", ("target", Identity.Entity(target, EntityManager))), target, user);
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<MobStateComponent> ent, ref CheckPulseDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        var target = Identity.Entity(ent, EntityManager);
        var (key, type) = ent.Comp.CurrentState switch
        {
            MobState.Dead => ("check-pulse-dead", PopupType.MediumCaution),
            MobState.Critical => ("check-pulse-critical", PopupType.Medium),
            _ => ("check-pulse-alive", PopupType.Small),
        };

        _popup.PopupClient(Loc.GetString(key, ("target", target)), ent, args.User, type);
    }
}
