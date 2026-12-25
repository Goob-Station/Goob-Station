using Content.Goobstation.Shared.Lavaland.Aggression;
using Content.Goobstation.Shared.Lavaland.MobPhases;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Lavaland.Audio;

public sealed partial class BossMusicSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IConfigurationManager _configManager = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static float _volumeSlider;
    private Entity<AudioComponent?>? _bossMusicStream;
    private BossMusicPrototype? _musicProto;
    private ProtoId<BossMusicPrototype>? _musicId;
    private ProtoId<BossMusicPrototype>? _pendingMusic;
    private EntityUid? _source;
    private TimeSpan _lastFadeUpdate;
    private int _appliedPhase;
    private bool _paused;

    // Need how much volume to change per tick and just remove it when it drops below "0"
    private readonly Dictionary<EntityUid, (float VolumeChange, bool Pause)> _fadingOut = new();

    // Need volume change per tick + target volume.
    private readonly Dictionary<EntityUid, (float VolumeChange, float TargetVolume)> _fadingIn = new();

    private readonly List<EntityUid> _fadeToRemove = new();

    private const float MinVolume = -32f;
    private const float DefaultDuration = 1f;

    public override void Initialize()
    {
        base.Initialize();

        if (_configManager.IsCVarRegistered(CCVars.LobbyMusicVolume.Name))
        {
            Subs.CVar(_configManager, CCVars.LobbyMusicVolume, BossVolumeCVarChanged, true);
        }
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _bossMusicStream = _audio.Stop(_bossMusicStream);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_timing.IsFirstTimePredicted) return;

        var delta = (float) (_timing.CurTime - _lastFadeUpdate).TotalSeconds;
        _lastFadeUpdate = _timing.CurTime;

        UpdatePhaseMusic();

        if (_fadingOut.Count == 0 && _fadingIn.Count == 0) return;

        UpdateFade(delta);
    }

    private void BossVolumeCVarChanged(float obj)
    {
        _volumeSlider = SharedAudioSystem.GainToVolume(obj);

        if (_bossMusicStream is not null && _musicProto is not null)
        {
            _audio.SetVolume(_bossMusicStream, _musicProto.Sound.Params.Volume + _volumeSlider);
        }
    }

    public void StartBossMusic(Entity<BossMusicComponent?> source)
    {
        if (!Resolve(source.Owner, ref source.Comp, false)) return;

        StartMusic(source.Comp.SoundId, source.Owner);
    }

    public void StartBossMusic(ProtoId<BossMusicPrototype> music)
    {
        StartMusic(music, null);
    }

    private void StartMusic(ProtoId<BossMusicPrototype> music, EntityUid? source)
    {
        if (!_timing.IsFirstTimePredicted || _player.LocalSession is null) return;

        if (_musicProto is not null || _bossMusicStream is not null) return;

        var ev = new BossMusicStartedEvent();
        RaiseLocalEvent(ref ev);

        _source = source;
        _appliedPhase = source is { } boss && TryComp(boss, out MobPhasesComponent? phases) ? phases.CurrentPhase : 0;

        PlayMusic(music);
    }

    private void PlayMusic(ProtoId<BossMusicPrototype> music)
    {
        var sound = _proto.Index(music);
        _musicProto = sound;
        _musicId = music;

        var stream = _audio.PlayGlobal(sound.Sound, Filter.Local(), false, AudioParams.Default.WithVolume(sound.Sound.Params.Volume + _volumeSlider).WithLoop(true));

        if (stream is null) return;

        _bossMusicStream = (stream.Value.Entity, stream.Value.Component);

        if (_musicProto.FadeIn)
        {
            FadeIn(_bossMusicStream, stream.Value.Component, sound.FadeInTime);
        }
    }

    public void EndAllMusic()
    {
        if (_musicProto is null || _bossMusicStream is null) return;

        if (_musicProto.FadeIn && !_paused)
        {
            FadeOut(_bossMusicStream, duration: _musicProto.FadeOutTime);
        }
        else
        {
            _audio.Stop(_bossMusicStream);
        }

        ClearState();
    }

    private void ClearState()
    {
        _musicProto = null;
        _musicId = null;
        _pendingMusic = null;
        _source = null;
        _bossMusicStream = null;
        _paused = false;
    }

    [SubscribeLocalEvent]
    private void OnMindRemoved(LocalPlayerDetachedEvent args)
    {
        EndAllMusic();
    }

    /// <summary>
    /// Raised when salvager escapes from lavaland (ohio reference)
    /// </summary>
    [SubscribeLocalEvent]
    private void OnPlayerParentChange(Entity<AggressorComponent> ent, ref EntParentChangedMessage args)
    {
        if (ent.Owner == _player.LocalEntity && args.OldMapId is not null)
        {
            EndAllMusic();
        }
    }

    [SubscribeLocalEvent]
    private void OnAggressorShutdown(Entity<AggressorComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Owner != _player.LocalEntity) return;

        EndAllMusic();
    }

    [SubscribeLocalEvent]
    private void OnRoundEnd(RoundEndMessageEvent args)
    {
        _audio.Stop(_bossMusicStream);
        ClearState();
    }

    #region Phases

    private void UpdatePhaseMusic()
    {
        if (_source is not { } source || _musicProto is null || _bossMusicStream is null) return;

        if (!TryComp(source, out MobPhasesComponent? phases) || !TryComp(source, out MobPhaseMusicComponent? music)) return;

        music.Phases.TryGetValue(phases.CurrentPhase, out var data);

        if (phases.CurrentPhase != _appliedPhase)
        {
            _appliedPhase = phases.CurrentPhase;
            _pendingMusic = data?.Music;
        }

        if (data is not null && ShouldPause(phases, data))
        {
            PauseMusic(data);
            return;
        }

        if (_pendingMusic is { } pending)
        {
            _pendingMusic = null;

            if (pending != _musicId)
            {
                SwapMusic(pending, data);
                return;
            }
        }

        if (_paused)
        {
            ResumeMusic(data);
        }
    }

    private bool ShouldPause(MobPhasesComponent phases, MobPhaseMusicData data)
    {
        if (!phases.Transitioning || !data.PauseOnTransition) return false;

        var duration = (float) (phases.TransitionEnd - phases.TransitionStart).TotalSeconds;
        var elapsed = (float) (_timing.CurTime - phases.TransitionStart).TotalSeconds;

        return elapsed < (data.ResumeDelay ?? duration);
    }

    private void PauseMusic(MobPhaseMusicData data)
    {
        if (_paused) return;

        _paused = true;
        FadeOut(_bossMusicStream, duration: data.PauseFadeTime, pause: true);
    }

    private void ResumeMusic(MobPhaseMusicData? data)
    {
        if (_musicProto is null) return;

        _paused = false;
        _audio.SetState(_bossMusicStream, AudioState.Playing);

        if (data?.ResumePosition is { } position)
        {
            _audio.SetPlaybackPosition(_bossMusicStream, position);
        }

        FadeIn(_bossMusicStream, duration: data?.ResumeFadeTime ?? DefaultDuration, target: _musicProto.Sound.Params.Volume + _volumeSlider);
    }

    private void SwapMusic(ProtoId<BossMusicPrototype> music, MobPhaseMusicData? data)
    {
        FadeOut(_bossMusicStream, duration: data?.SwapFadeTime ?? DefaultDuration);

        _paused = false;
        _bossMusicStream = null;
        PlayMusic(music);
    }

    #endregion

    #region Fades

    private void FadeOut(EntityUid? stream, AudioComponent? component = null, float duration = DefaultDuration, bool pause = false)
    {
        if (stream is null || !Resolve(stream.Value, ref component)) return;

        _fadingIn.Remove(stream.Value);

        if (duration <= 0f)
        {
            StopOrPause(stream.Value, pause);
            return;
        }

        var diff = component.Volume - MinVolume;
        _fadingOut[stream.Value] = (diff / duration, pause);
    }

    private void FadeIn(EntityUid? stream, AudioComponent? component = null, float duration = DefaultDuration, float? target = null)
    {
        if (stream is null || !Resolve(stream.Value, ref component) || component.Volume < MinVolume) return;

        _fadingOut.Remove(stream.Value);
        var targetVolume = target ?? component.Volume;

        if (duration <= 0f)
        {
            _audio.SetVolume(stream.Value, targetVolume, component);
            return;
        }

        var change = (MinVolume - targetVolume) / duration;
        _fadingIn[stream.Value] = (change, targetVolume);
        component.Volume = MinVolume;
    }

    private void StopOrPause(EntityUid stream, bool pause)
    {
        if (pause)
        {
            _audio.SetState(stream, AudioState.Paused);
        }
        else
        {
            _audio.Stop(stream);
        }
    }

    private void UpdateFade(float delta)
    {
        _fadeToRemove.Clear();

        foreach (var (stream, (change, pause)) in _fadingOut)
        {
            if (!TryComp(stream, out AudioComponent? component))
            {
                _fadeToRemove.Add(stream);
                continue;
            }

            var volume = component.Volume - change * delta;
            volume = MathF.Max(MinVolume, volume);
            _audio.SetVolume(stream, volume, component);

            if (component.Volume.Equals(MinVolume))
            {
                StopOrPause(stream, pause);
                _fadeToRemove.Add(stream);
            }
        }

        foreach (var stream in _fadeToRemove)
        {
            _fadingOut.Remove(stream);
        }

        _fadeToRemove.Clear();

        foreach (var (stream, (change, target)) in _fadingIn)
        {
            // Cancelled elsewhere
            if (!TryComp(stream, out AudioComponent? component))
            {
                _fadeToRemove.Add(stream);
                continue;
            }

            var volume = component.Volume - change * delta;
            volume = MathF.Min(target, volume);
            _audio.SetVolume(stream, volume, component);

            if (component.Volume.Equals(target))
            {
                _fadeToRemove.Add(stream);
            }
        }

        foreach (var stream in _fadeToRemove)
        {
            _fadingIn.Remove(stream);
        }
    }

    #endregion
}
