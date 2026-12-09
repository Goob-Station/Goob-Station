using Robust.Shared.GameStates;

namespace Content.Goobstation.Common.Silicons.Components;

/// <summary>
/// Marks a device with wires disabled by the station AI, so the AI can still reach it
/// to undo the change even if that change removed its power.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AiDigitalWiresComponent : Component;
