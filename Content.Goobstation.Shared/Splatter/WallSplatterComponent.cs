using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Splatter;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class WallSplatterComponent : Component
{
    [DataField]
    public int MaxDrops = 28;

    [DataField]
    public int MaxPalette = 3;

    [ViewVariables, AutoNetworkedField]
    public Vector2i Face;

    [ViewVariables, AutoNetworkedField]
    public List<SplatterDrop> Drops = new();

    [ViewVariables, AutoNetworkedField]
    public List<SplatterColor> Palette = new();

    [ViewVariables, AutoNetworkedField]
    public int NextIndex;
}
