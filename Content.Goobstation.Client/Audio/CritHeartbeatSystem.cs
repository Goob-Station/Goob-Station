using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Splatter;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Robust.Client.Audio;
using Robust.Client.Player;
using Robust.Client.Timing;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Player;

namespace Content.Goobstation.Client.Audio;

public sealed partial class CritHeartbeatSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IClientGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private CritHeartbeatRhythmSystem _rhythm = default!;

    private static readonly SoundSpecifier BeatSound =
        new SoundPathSpecifier("/Audio/_Goobstation/Heretic/heartbeat.ogg");

    private const float LoudGain = 0.8f;
    private const float FaintGain = 0.3f;
    private const float RacingGain = 0.6f;

    private const uint MaxCatchUpTicks = 5;
    private const uint MaxResyncTicks = 60;

    private uint _lastTick;
    private float _volume;

    public override void Initialize()
    {
        base.Initialize();

        UpdatesOutsidePrediction = true;
        Subs.CVar(_cfg, GoobCVars.HeartbeatVolume, value => _volume = value, true);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_timing.IsFirstTimePredicted
            || _volume <= 0f
            || _player.LocalEntity is not { } player
            || !TryComp(player, out MobStateComponent? state)
            || !IsAudible(player, state)
            || !AdvanceToBeat(player))
            return;

        var loudness = state.CurrentState == MobState.Critical
            ? MathHelper.Lerp(LoudGain, FaintGain, _rhythm.GetDecline(player))
            : RacingGain;
        var gain = loudness * _volume;
        var audioParams = AudioParams.Default.WithVolume(SharedAudioSystem.GainToVolume(gain));
        _audio.PlayGlobal(BeatSound, Filter.Local(), false, audioParams);
    }

    private bool IsAudible(EntityUid player, MobStateComponent state)
    {
        return state.CurrentState == MobState.Critical
            || state.CurrentState == MobState.Alive
            && TryComp(player, out HeartRateComponent? heart)
            && heart.Rhythm == HeartRhythm.Racing;
    }

    private bool AdvanceToBeat(EntityUid player)
    {
        var tick = IsBloodPredicted(player) ? _timing.CurTick.Value : _timing.LastRealTick.Value;
        var start = _lastTick + 1;
        if (tick >= start + MaxCatchUpTicks || start > tick + MaxResyncTicks)
            start = tick;

        var beat = false;
        for (var i = start; i <= tick; i++)
        {
            beat |= _rhythm.IsBeat(player, i);
            _lastTick = i;
        }

        return beat;
    }

    private bool IsBloodPredicted(EntityUid player)
    {
        return _timing.InPrediction
            && (!TryComp(player, out PullableComponent? pullable) || pullable.Puller is null);
    }
}
