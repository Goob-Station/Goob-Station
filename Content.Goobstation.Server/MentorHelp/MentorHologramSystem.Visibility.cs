using Content.Goobstation.Common.Chat;
using Content.Goobstation.Shared.Highlight;
using Content.Goobstation.Shared.MentorHelp;
using Content.Server.Administration;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Eye;
using Robust.Server.GameObjects;
using Robust.Shared.Enums;
using Robust.Shared.Player;

namespace Content.Goobstation.Server.MentorHelp;

public sealed partial class MentorHologramSystem
{
    [Dependency] private EyeSystem _eye = default!;

    private const int HologramMask = (int) VisibilityFlags.MentorHologram;

    private readonly HashSet<ICommonSession> _audience = new();

    private void InitializeVisibility()
    {
        _admin.OnPermsChanged += OnPermsChanged;
    }

    private void ShutdownVisibility()
    {
        _admin.OnPermsChanged -= OnPermsChanged;
    }

    public void AddObservers(EntityUid uid, HashSet<ICommonSession> sessions)
    {
        if (!TryComp<MentorHologramComponent>(uid, out var hologram))
            return;

        var position = _transform.GetMapCoordinates(uid);
        foreach (var session in _player.Sessions)
        {
            if (session.AttachedEntity is { } attached
                && _mentorHelp.CanModerate(session)
                && _transform.GetMapCoordinates(attached).InRange(position, hologram.VoiceRange))
                sessions.Add(session);
        }
    }

    public bool TryGetAudience(EntityUid uid, HashSet<ICommonSession> sessions)
    {
        sessions.Clear();
        if (!TryComp<MentorProjectionComponent>(uid, out var projection))
            return false;

        if (_player.TryGetSessionById(projection.Mentor, out var mentor) && mentor.Status == SessionStatus.InGame)
            sessions.Add(mentor);

        if (_player.TryGetSessionById(projection.Player, out var player) && player.Status == SessionStatus.InGame)
            sessions.Add(player);

        AddObservers(uid, sessions);
        return true;
    }

    private void OnPermsChanged(AdminPermsChangedEventArgs args)
    {
        if (args.Player.AttachedEntity is { } attached)
            SetHologramVision(attached, _mentorHelp.CanModerate(args.Player));
    }

    [SubscribeLocalEvent]
    private void OnPlayerAttached(PlayerAttachedEvent args)
    {
        SetHologramVision(args.Entity, _mentorHelp.CanModerate(args.Player));
    }

    [SubscribeLocalEvent]
    private void OnPlayerDetached(PlayerDetachedEvent args)
    {
        SetHologramVision(args.Entity, false);
    }

    [SubscribeLocalEvent]
    private void OnGetVisMask(ref GetVisMaskEvent args)
    {
        if (TryComp<ActorComponent>(args.Entity, out var actor) && _mentorHelp.CanModerate(actor.PlayerSession))
            args.VisibilityMask |= HologramMask;
    }

    private void SetHologramVision(EntityUid uid, bool visible)
    {
        if (TerminatingOrDeleted(uid) || !TryComp<EyeComponent>(uid, out var eye))
            return;

        var mask = visible ? eye.VisibilityMask | HologramMask : eye.VisibilityMask & ~HologramMask;
        _eye.SetVisibilityMask(uid, mask, eye);
    }

    [SubscribeLocalEvent]
    private void OnChatRedirect(Entity<MentorProjectionComponent> ent, ref ChatRedirectEvent args)
    {
        args.Handled = true;

        if (args.Player is not { } player)
            return;

        var text = args.Emote ? $"*{args.Message.Trim()}*" : RemovePrefix(args.Message.Trim());
        _mentorHelp.SendMessage(player, ent.Comp.Ticket, text);
    }

    private static string RemovePrefix(string text)
    {
        if (text.Length == 0)
            return text;

        switch (text[0])
        {
            case SharedChatSystem.RadioCommonPrefix:
            case SharedChatSystem.LocalPrefix:
                return text[1..];

            case SharedChatSystem.RadioChannelPrefix:
            case SharedChatSystem.RadioChannelAltPrefix:
                return text.Length > 2 && char.IsLetter(text[1]) && text[2] == ' ' ? text[2..] : text;

            default:
                return text;
        }
    }

    [SubscribeLocalEvent]
    private void OnHighlightAction(Entity<MentorProjectionComponent> ent, ref MentorHighlightActionEvent args)
    {
        if (args.Handled || !TryComp<MentorHologramComponent>(ent, out var hologram))
            return;

        args.Handled = true;

        if (ent.Comp.Highlighted == args.Target && _timing.CurTime < ent.Comp.HighlightEnd)
        {
            ClearHighlight(ent);
            return;
        }

        ent.Comp.Highlighted = args.Target;
        ent.Comp.HighlightEnd = _timing.CurTime + hologram.HighlightDuration;
        SendHighlight(ent, GetNetEntity(args.Target), hologram.HighlightColor);

        _player.TryGetSessionById(ent.Comp.Player, out var player);
        _player.TryGetSessionById(ent.Comp.Mentor, out var mentor);
        _adminLog.Add(LogType.MentorHelp, LogImpact.Low,
            $"{mentor:mentor} highlighted {args.Target:target} for {player:player} in mentor ticket {ent.Comp.Ticket}");
    }

    private void ClearHighlight(Entity<MentorProjectionComponent> ent)
    {
        if (ent.Comp.Highlighted == null)
            return;

        ent.Comp.Highlighted = null;
        SendHighlight(ent, null, Color.White);
    }

    private void SendHighlight(Entity<MentorProjectionComponent> ent, NetEntity? target, Color color)
    {
        TryGetAudience(ent, _audience);
        var ev = new EntityHighlightEvent(GetNetEntity(ent), target, color, ent.Comp.HighlightEnd);

        foreach (var session in _audience)
        {
            RaiseNetworkEvent(ev, session);
        }
    }
}
