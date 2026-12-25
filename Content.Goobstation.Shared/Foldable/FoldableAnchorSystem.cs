using Content.Shared.Construction.Components;
using Content.Shared.Foldable;
using Content.Shared.Popups;

namespace Content.Goobstation.Shared.Foldable;

public sealed partial class FoldableAnchorSystem : EntitySystem
{
    [Dependency] private FoldableSystem _foldable = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnFoldAttempt(Entity<FoldableAnchorComponent> ent, ref FoldAttemptEvent args)
    {
        if (Transform(ent).Anchored)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnAnchorAttempt(Entity<FoldableAnchorComponent> ent, ref AnchorAttemptEvent args)
    {
        if (args.Cancelled || !_foldable.IsFolded(ent))
            return;

        args.Cancel();
        _popup.PopupClient(Loc.GetString("foldable-unfold-first", ("object", ent.Owner)), ent, args.User);
    }
}
