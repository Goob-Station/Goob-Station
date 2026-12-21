using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.GridMusic;

/// <summary>
/// Plays music when you step on a grid. Fades it back to where it was playing if you leave the grid
/// and come back within a certain timeframe.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class GridMusicComponent : Component
{
    [DataField(required: true)]
    public SoundSpecifier Sound;

    [DataField]
    public float FadeInTime = 2f;

    [DataField]
    public float FadeOutTime = 2f;

    /// <summary>
    /// When you leave the grid, the song can be resumed so long as you reenter it within this timeframe.
    /// </summary>
    [DataField]
    public TimeSpan ResumeTime = TimeSpan.FromSeconds(30);
}
