using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.StationRadio.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class VinylComponent : Component
{
    /// <summary>
    /// What song should be played when the vinyl is played.
    /// </summary>
    [DataField]
    public SoundSpecifier Song;

    /// <summary>
    /// The name of the song.
    /// </summary>
    [DataField]
    public string Name = "???";

    /// <summary>
    /// The writer of the song.
    /// </summary>
    [DataField]
    public string Artist = "Unknown";

    [DataField]
    public AudioParams DefaultParams = AudioParams.Default.WithVolume(3f).WithMaxDistance(4.5f);
}
