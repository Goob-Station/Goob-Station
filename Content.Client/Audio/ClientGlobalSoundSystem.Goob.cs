using Content.Goobstation.Common.CCVar;
using Content.Shared.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Client.Audio;

public sealed partial class ClientGlobalSoundSystem
{
    private readonly Dictionary<StationEventMusicType, float> _eventMusicBaseVolume = new();
    private float _eventMusicGain = 1f;

    private void InitializeGoob()
    {
        Subs.CVar(_cfg, GoobCVars.EventMusicVolume, OnEventMusicVolumeChanged, true);
    }

    private bool IsEventMusicPlaying(StationEventMusicType type)
    {
        if (!_eventAudio.TryGetValue(type, out var stream))
            return false;

        if (stream is { } uid && Exists(uid))
            return true;

        _eventAudio.Remove(type);
        return false;
    }

    private AudioParams ApplyEventMusicVolume(StationEventMusicType type, AudioParams? audioParams)
    {
        var baseParams = audioParams ?? AudioParams.Default;
        _eventMusicBaseVolume[type] = baseParams.Volume;
        return baseParams.WithVolume(baseParams.Volume + SharedAudioSystem.GainToVolume(_eventMusicGain));
    }

    private void OnEventMusicVolumeChanged(float gain)
    {
        _eventMusicGain = gain;

        foreach (var (type, stream) in _eventAudio)
        {
            if (stream != null && _eventMusicBaseVolume.TryGetValue(type, out var baseVolume))
                _audio.SetVolume(stream, baseVolume + SharedAudioSystem.GainToVolume(gain));
        }
    }
}
