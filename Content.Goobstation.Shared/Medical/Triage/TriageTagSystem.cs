using Content.Shared.Examine;
using Content.Shared.Foldable;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Storage.Components;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;

namespace Content.Goobstation.Shared.Medical.Triage;

public sealed partial class TriageTagSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private const int LevelCount = 4;

    [SubscribeLocalEvent]
    private void OnUseInHand(Entity<TriageTagComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ent.Comp.Level = (TriageLevel) (((int) ent.Comp.Level + 1) % LevelCount);
        Dirty(ent);
        _appearance.SetData(ent, TriageTagVisuals.Level, ent.Comp.Level);
        _popup.PopupClient(Loc.GetString($"triage-tag-selected-{GetId(ent.Comp.Level)}"), ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<TriageTagComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled
            || !args.CanReach
            || args.Target is not { } target
            || !_whitelist.IsValid(ent.Comp.Whitelist, target)
            || TryComp<FoldableComponent>(target, out var foldable) && foldable.IsFolded)
            return;

        args.Handled = true;
        SetCopied(target, false);
        if (TryComp<TriagedComponent>(target, out var current) && current.Level == ent.Comp.Level)
        {
            RemoveTag(target, args.User);
            return;
        }

        SetTag(target, ent.Comp.Level);
        _popup.PopupPredicted(
            Loc.GetString($"triage-tag-applied-{GetId(ent.Comp.Level)}", ("target", Identity.Entity(target, EntityManager))),
            target,
            args.User);
    }

    [SubscribeLocalEvent]
    private void OnStorageClosed(Entity<TriageTagStorageComponent> ent, ref StorageAfterCloseEvent args)
    {
        if (!TryComp<EntityStorageComponent>(ent, out var storage))
            return;

        foreach (var contained in storage.Contents.ContainedEntities)
        {
            if (!TryComp<TriagedComponent>(contained, out var triaged))
                continue;

            SetTag(ent, triaged.Level);
            SetCopied(ent, true);
            return;
        }
    }

    [SubscribeLocalEvent]
    private void OnStorageOpened(Entity<TriageTagStorageComponent> ent, ref StorageAfterOpenEvent args)
    {
        if (!ent.Comp.Copied)
            return;

        SetCopied(ent, false);
        RemComp<TriagedComponent>(ent);
    }

    [SubscribeLocalEvent]
    private void OnFolded(Entity<TriagedComponent> ent, ref FoldedEvent args)
    {
        if (args.IsFolded)
            RemComp<TriagedComponent>(ent);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<TriagedComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("triage-tag-remove-verb"),
            Act = () => RemoveTag(ent, user),
        });
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<TriagedComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(
            $"triage-tag-examine-{GetId(ent.Comp.Level)}",
            ("target", Identity.Entity(ent, EntityManager))));
    }

    private void SetTag(EntityUid target, TriageLevel level)
    {
        var triaged = EnsureComp<TriagedComponent>(target);
        triaged.Level = level;
        Dirty(target, triaged);
    }

    private void SetCopied(EntityUid target, bool copied)
    {
        if (!TryComp<TriageTagStorageComponent>(target, out var storage) || storage.Copied == copied)
            return;

        storage.Copied = copied;
        Dirty(target, storage);
    }

    private void RemoveTag(EntityUid target, EntityUid user)
    {
        if (!RemComp<TriagedComponent>(target))
            return;

        _popup.PopupPredicted(
            Loc.GetString("triage-tag-removed", ("target", Identity.Entity(target, EntityManager))),
            target,
            user);
    }

    private static string GetId(TriageLevel level)
    {
        return level switch
        {
            TriageLevel.Yellow => "yellow",
            TriageLevel.Red => "red",
            TriageLevel.Black => "black",
            _ => "green",
        };
    }
}
