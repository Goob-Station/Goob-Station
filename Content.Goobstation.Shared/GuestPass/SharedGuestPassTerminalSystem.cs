using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.GuestPass;

public abstract partial class SharedGuestPassTerminalSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected ItemSlotsSystem ItemSlots = default!;

    public EntityUid? GetInsertedId(Entity<GuestPassTerminalComponent> ent)
    {
        return ItemSlots.GetItemOrNull(ent, ent.Comp.IdSlot);
    }

    public bool IsAuthorized(Entity<GuestPassTerminalComponent> ent)
    {
        if (GetInsertedId(ent) is not { } id || !TryComp<AccessComponent>(id, out var access))
            return false;

        return ent.Comp.RequiredAccess.Count == 0 || ent.Comp.RequiredAccess.Overlaps(access.Tags);
    }

    public HashSet<ProtoId<AccessLevelPrototype>> GetGrantableAccess(Entity<GuestPassTerminalComponent> ent)
    {
        var grantable = new HashSet<ProtoId<AccessLevelPrototype>>();
        if (!IsAuthorized(ent) || GetInsertedId(ent) is not { } id || !TryComp<AccessComponent>(id, out var access))
            return grantable;

        var fullGrant = access.Tags.Contains(ent.Comp.FullGrantAccess);
        foreach (var groupId in ent.Comp.AccessGroups)
        {
            if (!ProtoMan.Resolve(groupId, out var group))
                continue;

            foreach (var level in group.Tags)
            {
                if (!ProtoMan.Resolve(level, out var levelProto) || !levelProto.CanAddToIdCard)
                    continue;

                if (fullGrant || access.Tags.Contains(level))
                    grantable.Add(level);
            }
        }

        return grantable;
    }

    public bool IsOnCooldown(Entity<GuestPassTerminalComponent> ent)
    {
        return Timing.CurTime < ent.Comp.NextPrint;
    }

    [SubscribeLocalEvent]
    private void OnPassExamined(Entity<GuestPassComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(GuestPassComponent)))
        {
            if (TryComp<ExpireIdCardComponent>(ent, out var expire))
            {
                var remaining = expire.ExpireTime - Timing.CurTime;
                args.PushMarkup(ent.Comp.Expired || remaining <= TimeSpan.Zero
                    ? Loc.GetString("guest-pass-examine-expired")
                    : Loc.GetString("guest-pass-examine-expires", ("time", $"{(int) remaining.TotalMinutes:00}:{remaining.Seconds:00}")));
            }

            if (!ent.Comp.Expired && TryComp<AccessComponent>(ent, out var access) && access.Tags.Count > 0)
            {
                var names = new List<string>();
                foreach (var tag in access.Tags)
                {
                    if (ProtoMan.Resolve(tag, out var level))
                        names.Add(level.GetAccessLevelName());
                }

                names.Sort();
                args.PushMarkup(Loc.GetString("guest-pass-examine-access", ("access", string.Join(", ", names))));
            }

            if (!string.IsNullOrEmpty(ent.Comp.IssuedBy))
                args.PushMarkup(Loc.GetString("guest-pass-examine-issuer", ("issuer", FormattedMessage.EscapeText(ent.Comp.IssuedBy))));

            if (!string.IsNullOrEmpty(ent.Comp.Reason))
                args.PushMarkup(Loc.GetString("guest-pass-examine-reason", ("reason", FormattedMessage.EscapeText(ent.Comp.Reason))));
        }
    }
}
