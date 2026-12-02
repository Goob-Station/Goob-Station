using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Lavaland.Mobs;

/// <summary>
///     Marker for whether a mob is fauna.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class FaunaComponent : Component;
