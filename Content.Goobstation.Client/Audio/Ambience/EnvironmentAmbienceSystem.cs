using System.Linq;
using Content.Client.Gameplay;
using Content.Goobstation.Client.Audio.Propagation;
using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Shared.Audio;
using Content.Shared.Random.Rules;
using Robust.Client.Audio;
using Robust.Client.Player;
using Robust.Client.State;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Audio.Ambience;

public sealed partial class EnvironmentAmbienceSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IStateManager _state = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private RulesSystem _rules = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SoundPropagationSystem _propagation = default!;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);
    private const float SilentGain = 0.0001f;

    private readonly List<PlayingLoop> _playing = new();
    private readonly Dictionary<AmbientOneShotPrototype, TimeSpan> _nextOneShots = new();
    private List<AmbientLoopPrototype> _loops = new();
    private AmbientLoopPrototype? _wanted;
    private TimeSpan _nextCheck;
    private float _loopGain;
    private float _oneShotGain;

    public override void Initialize()
    {
        base.Initialize();

        UpdatesOutsidePrediction = true;
        UpdatesAfter.Add(typeof(AudioSystem));

        Subs.CVar(_cfg, GoobCVars.StationHumVolume, value => _loopGain = value, true);
        Subs.CVar(_cfg, GoobCVars.EnvironmentVolume, value => _oneShotGain = value, true);
        LoadPrototypes();
    }

    [SubscribeLocalEvent]
    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<AmbientLoopPrototype>() || args.WasModified<AmbientOneShotPrototype>())
            LoadPrototypes();
    }

    private void LoadPrototypes()
    {
        _wanted = null;
        _loops = _proto.EnumeratePrototypes<AmbientLoopPrototype>().OrderByDescending(loop => loop.Priority).ToList();
        _nextOneShots.Clear();
        foreach (var oneShot in _proto.EnumeratePrototypes<AmbientOneShotPrototype>())
        {
            _nextOneShots[oneShot] = NextOneShot(oneShot);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_player.LocalEntity == null)
            StopLoops();

        if (!_timing.IsFirstTimePredicted || _timing.RealTime < _nextCheck)
            return;

        _nextCheck = _timing.RealTime + CheckInterval;
        _wanted = null;

        if (_state.CurrentState is not GameplayState
            || _player.LocalEntity is not { } player
            || Transform(player).MapID == MapId.Nullspace)
            return;

        _wanted = _loops.FirstOrDefault(loop => _rules.IsTrue(player, _proto.Index(loop.Rules)));
        if (_wanted != null && _playing.All(loop => loop.Prototype != _wanted))
            StartLoop(_wanted);

        foreach (var oneShot in _nextOneShots.Keys.ToArray())
        {
            if (_timing.RealTime < _nextOneShots[oneShot])
                continue;

            _nextOneShots[oneShot] = NextOneShot(oneShot);
            if (_rules.IsTrue(player, _proto.Index(oneShot.Rules)))
                PlayOneShot(oneShot, player);
        }
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        for (var i = _playing.Count - 1; i >= 0; i--)
        {
            var loop = _playing[i];
            if (!TryComp(loop.Entity, out AudioComponent? audio))
            {
                _playing.RemoveAt(i);
                continue;
            }

            var step = frameTime / MathF.Max((float) loop.Prototype.FadeTime.TotalSeconds, 0.01f);
            loop.Fade = Math.Clamp(loop.Fade + (loop.Prototype == _wanted ? step : -step), 0f, 1f);
            if (loop.Fade <= 0f)
            {
                QueueDel(loop.Entity);
                _playing.RemoveAt(i);
                continue;
            }

            audio.Volume = audio.Params.Volume
                           + SharedAudioSystem.GainToVolume(MathF.Max(loop.Fade * _loopGain, SilentGain));
            audio.Occlusion = _propagation.ExtraOcclusion;
        }
    }

    private void StartLoop(AmbientLoopPrototype loop)
    {
        var stream = _audio.PlayGlobal(loop.Sound, Filter.Local(), false, loop.Sound.Params.WithLoop(true));
        if (stream != null)
            _playing.Add(new PlayingLoop(stream.Value.Entity, loop));
    }

    private void StopLoops()
    {
        foreach (var loop in _playing)
        {
            QueueDel(loop.Entity);
        }

        _playing.Clear();
    }

    private void PlayOneShot(AmbientOneShotPrototype oneShot, EntityUid player)
    {
        if (_oneShotGain <= 0f)
            return;

        var offset = _random.NextAngle().ToVec() * _random.NextFloat(oneShot.MinDistance, oneShot.MaxDistance);
        var coordinates = _transform.GetMoverCoordinates(player).Offset(offset);
        var volume = oneShot.Sound.Params.Volume + SharedAudioSystem.GainToVolume(_oneShotGain);
        _audio.PlayStatic(oneShot.Sound, Filter.Local(), coordinates, false, oneShot.Sound.Params.WithVolume(volume));
    }

    private TimeSpan NextOneShot(AmbientOneShotPrototype oneShot)
    {
        return _timing.RealTime + _random.Next(oneShot.MinInterval, oneShot.MaxInterval);
    }

    private sealed class PlayingLoop(EntityUid entity, AmbientLoopPrototype prototype)
    {
        public readonly EntityUid Entity = entity;
        public readonly AmbientLoopPrototype Prototype = prototype;
        public float Fade;
    }
}
