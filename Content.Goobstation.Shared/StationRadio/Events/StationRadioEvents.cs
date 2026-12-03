using Robust.Shared.Audio;

namespace Content.Goobstation.Shared.StationRadio.Events;

[ByRefEvent]
public record struct StationRadioMediaPlayAttemptEvent(bool Mute);

[ByRefEvent]
public readonly record struct StationRadioMediaStoppedEvent;

[Serializable]
public record StationRadioData(SoundSpecifier Song, string SongName, string Artist, TimeSpan Time, AudioParams Parms);
