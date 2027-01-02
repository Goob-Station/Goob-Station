using Content.Goobstation.Common.Religion;
using Content.Goobstation.Shared.Bible;
using Content.Goobstation.Shared.Wraith.Curses;
using Content.Goobstation.Shared.Wraith.Events;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;

namespace Content.Goobstation.Server.Wraith.Curses;

public sealed partial class CurseHolderSystem : SharedCurseHolderSystem
{
    [Dependency] private SharedPopupSystem _popupSystem = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    [SubscribeLocalEvent]
    private void OnBibleSmite(Entity<CurseHolderComponent> ent, ref BibleUsedEvent args)
    {
        if (HasComp<BibleUserComponent>(args.User))
        {
            Cleanse(ent, args.User);
            return;
        }

        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, ent.Comp.UntrainedCleanseDelay, new CurseCleanseDoAfterEvent(), eventTarget: ent.Owner, target: ent.Owner)
        {
            BreakOnMove = true,
            NeedHand = true,
            BreakOnDropItem = true,
            BlockDuplicate = false,
            CancelDuplicate = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
        _popupSystem.PopupEntity(Loc.GetString("curse-cleansing-not-chaplain"), ent.Owner, ent.Owner, PopupType.Medium);
    }

    [SubscribeLocalEvent]
    private void OnCleanseDoAfter(Entity<CurseHolderComponent> ent, ref CurseCleanseDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled) return;

        Cleanse(ent, args.User);
        args.Handled = true;
    }

    private void Cleanse(Entity<CurseHolderComponent> ent, EntityUid user)
    {
        _popupSystem.PopupEntity(Loc.GetString("curse-not-anymore"), ent.Owner, ent.Owner, PopupType.Medium);
        _popupSystem.PopupEntity(Loc.GetString("curse-cleansed-other", ("target", Identity.Entity(ent.Owner, EntityManager))), ent.Owner, user, PopupType.Medium);
        _audio.PlayPvs(ent.Comp.CleanseSound, ent.Owner);
        RemCompDeferred<CurseHolderComponent>(ent.Owner);
    }
}
