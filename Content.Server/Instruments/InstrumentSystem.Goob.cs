using Content.Goobstation.Common.CCVar;
using Content.Server.Chat.Managers;
using Content.Server.Players.RateLimiting;
using Content.Shared.Instruments;
using Content.Shared.Players.RateLimiting;
using Content.Shared.Popups;
using Robust.Shared.Player;

namespace Content.Server.Instruments;

public sealed partial class InstrumentSystem
{
    [Dependency] private readonly IChatManager _chat = default!;
    [Dependency] private readonly PlayerRateLimitManager _rateLimit = default!;

    private const string PlaybackRateLimitKey = "InstrumentPlayback";

    private void InitializeRateLimits()
    {
        _rateLimit.Register(PlaybackRateLimitKey,
            new RateLimitRegistration(GoobCVars.MidiPlaybackRateLimitPeriod,
                GoobCVars.MidiPlaybackRateLimitCount,
                OnPlaybackLimited,
                GoobCVars.MidiPlaybackRateLimitAnnounceAdminsDelay,
                OnPlaybackLimitedAlert));
    }

    private void OnPlaybackLimited(ICommonSession session)
    {
        _popup.PopupCursor(Loc.GetString("instrument-component-finger-cramps-max-message"), session, PopupType.LargeCaution);
    }

    private void OnPlaybackLimitedAlert(ICommonSession session)
    {
        _chat.SendAdminAlert(Loc.GetString("instrument-playback-rate-limit-admin-announcement", ("player", session.Name)));
    }

    private bool TryCountPlayback(EntityUid uid, ICommonSession session)
    {
        if (_rateLimit.CountAction(session, PlaybackRateLimitKey) == RateLimitStatus.Allowed)
            return true;

        _bui.CloseUi(uid, InstrumentUiKey.Key);
        return false;
    }
}
