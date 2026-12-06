namespace Content.Goobstation.Shared.Lavaland.Megafauna.Components;

// TO DO: Refactor so this can be altered by systems when needed with more configs.

[RegisterComponent]
public sealed partial class MegafaunaAnchorComponent : Component
{
    [ViewVariables]
    public bool Anchored;
}
