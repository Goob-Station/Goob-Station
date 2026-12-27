using System.Linq;
using Content.Goobstation.Shared.GuestPass;
using Content.Server.Administration.Logs;
using Content.Server.GameTicking;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Paper;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Goobstation.Server.GuestPass;

public sealed partial class GuestPassTerminalSystem : SharedGuestPassTerminalSystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private SharedAccessSystem _access = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;

    [SubscribeLocalEvent]
    private void OnIssue(Entity<GuestPassTerminalComponent> ent, ref GuestPassIssueMessage args)
    {
        if (IsOnCooldown(ent)
            || GetInsertedId(ent) is not { } id
            || !TryComp<IdCardComponent>(id, out var idCard))
            return;

        var grantable = GetGrantableAccess(ent);
        var access = args.Access.Where(grantable.Contains).ToHashSet();
        if (access.Count == 0)
            return;

        var duration = TimeSpan.FromMinutes(Math.Clamp(args.DurationMinutes, 1, ent.Comp.MaxDurationMinutes));
        var guestName = Clean(args.GuestName, ent.Comp.MaxNameLength);
        var reason = Clean(args.Reason, ent.Comp.MaxReasonLength);
        if (string.IsNullOrEmpty(reason))
            reason = Loc.GetString("guest-pass-unspecified");

        var number = _random.Next(0, 10000).ToString("D4");
        var issuer = Loc.GetString("guest-pass-issuer-format",
            ("name", idCard.FullName ?? Loc.GetString("guest-pass-unspecified")),
            ("job", idCard.LocalizedJobTitle ?? string.Empty));

        var pass = SpawnAtPosition(ent.Comp.PassPrototype, Transform(ent).Coordinates);
        _access.TrySetTags(pass, access);
        if (!string.IsNullOrEmpty(guestName))
            _idCard.TryChangeFullName(pass, guestName);
        _idCard.SetExpireTime(pass, Timing.CurTime + duration);
        _meta.SetEntityName(pass, Loc.GetString("guest-pass-name", ("number", number)));

        var passComp = EnsureComp<GuestPassComponent>(pass);
        passComp.Reason = reason;
        passComp.IssuedBy = issuer;
        Dirty(pass, passComp);

        _hands.PickupOrDrop(args.Actor, pass);

        var now = _ticker.RoundDuration();
        var accessNames = access
            .Select(a => ProtoMan.Index(a).GetAccessLevelName())
            .Order();

        ent.Comp.Log.Add(Loc.GetString("guest-pass-log-entry",
            ("time", FormatTime(now)),
            ("number", number),
            ("issuer", issuer),
            ("guest", string.IsNullOrEmpty(guestName) ? Loc.GetString("guest-pass-unspecified") : guestName),
            ("reason", reason),
            ("access", string.Join(", ", accessNames)),
            ("expires", FormatTime(now + duration))));

        if (ent.Comp.Log.Count > ent.Comp.MaxLogEntries)
            ent.Comp.Log.RemoveRange(0, ent.Comp.Log.Count - ent.Comp.MaxLogEntries);

        ent.Comp.NextPrint = Timing.CurTime + ent.Comp.PrintCooldown;
        Dirty(ent);

        _audio.PlayPvs(ent.Comp.PrintSound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(args.Actor):player} issued guest pass {ToPrettyString(pass):entity} for {duration.TotalMinutes} minutes with access [{string.Join(", ", access)}] using {ToPrettyString(id):entity}");
    }

    [SubscribeLocalEvent]
    private void OnPrintLog(Entity<GuestPassTerminalComponent> ent, ref GuestPassPrintLogMessage args)
    {
        if (IsOnCooldown(ent) || ent.Comp.Log.Count == 0)
            return;

        var content = Loc.GetString("guest-pass-log-paper-header", ("terminal", Name(ent))) + "\n\n"
            + string.Join("\n\n", ent.Comp.Log.Select(FormattedMessage.EscapeText));

        var paper = SpawnAtPosition(ent.Comp.LogPaperPrototype, Transform(ent).Coordinates);
        _meta.SetEntityName(paper, Loc.GetString("guest-pass-log-paper-name"));
        _paper.SetContent(paper, content);
        _hands.PickupOrDrop(args.Actor, paper);

        ent.Comp.NextPrint = Timing.CurTime + ent.Comp.PrintCooldown;
        Dirty(ent);

        _audio.PlayPvs(ent.Comp.PrintSound, ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<GuestPassComponent, ExpireIdCardComponent>();
        while (query.MoveNext(out var uid, out var pass, out var expire))
        {
            if (pass.Expired)
                continue;

            if (expire.Expired)
            {
                pass.Expired = true;
                Dirty(uid, pass);
                _appearance.SetData(uid, GuestPassVisuals.State, GuestPassState.Expired);
                continue;
            }

            if (pass.Expiring || expire.ExpireTime - Timing.CurTime > pass.WarningTime)
                continue;

            pass.Expiring = true;
            _appearance.SetData(uid, GuestPassVisuals.State, GuestPassState.Expiring);
        }
    }

    private static string Clean(string text, int maxLength)
    {
        text = text.Trim();
        return text.Length > maxLength ? text[..maxLength] : text;
    }

    private static string FormatTime(TimeSpan time)
    {
        return $"{(int) time.TotalHours:00}:{time.Minutes:00}";
    }
}
