using Content.Goobstation.Shared.Lavaland.Aggression;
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
    private TimeSpan _lastFadeUpdate;

    // Need how much volume to change per tick and just remove it when it drops below "0"
    private readonly Dictionary<EntityUid, float> _fadingOut = new();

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

        StartBossMusic(source.Comp.SoundId);
    }

    public void StartBossMusic(ProtoId<BossMusicPrototype> music)
    {
        if (!_timing.IsFirstTimePredicted || _player.LocalSession is null) return;

        if (_musicProto is not null || _bossMusicStream is not null) return;

        var ev = new BossMusicStartedEvent();
        RaiseLocalEvent(ref ev);

        var sound = _proto.Index(music);
        _musicProto = sound;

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

        if (_musicProto.FadeIn)
        {
            FadeOut(_bossMusicStream, duration: _musicProto.FadeOutTime);
        }
        else
        {
            _audio.Stop(_bossMusicStream);
        }

        _musicProto = null;
        _bossMusicStream = null;
    }

    [SubscribeLocalEvent]
    private void OnMindRemoved(LocalPlayerDetachedEvent args)
    {
        EndAllMusic();
    }

    [SubscribeLocalEvent]
    private void OnAggressorShutdown(Entity<AggressorComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Owner != _player.LocalEntity) return;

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
    private void OnRoundEnd(RoundEndMessageEvent args)
    {
        _bossMusicStream = _audio.Stop(_bossMusicStream);
    }

    #region Fades

    private void FadeOut(EntityUid? stream, AudioComponent? component = null, float duration = DefaultDuration)
    {
        if (stream is null || duration <= 0f || !Resolve(stream.Value, ref component)) return;

        _fadingIn.Remove(stream.Value);
        var diff = component.Volume - MinVolume;
        _fadingOut.Add(stream.Value, diff / duration);
    }

    private void FadeIn(EntityUid? stream, AudioComponent? component = null, float duration = DefaultDuration)
    {
        if (stream is null || duration <= 0f || !Resolve(stream.Value, ref component) || component.Volume < MinVolume) return;

        _fadingOut.Remove(stream.Value);
        var curVolume = component.Volume;
        var change = (MinVolume - curVolume) / duration;
        _fadingIn.Add(stream.Value, (change, component.Volume));
        component.Volume = MinVolume;
    }

    private void UpdateFade(float delta)
    {
        _fadeToRemove.Clear();

        foreach (var (stream, change) in _fadingOut)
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
                _audio.Stop(stream);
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
