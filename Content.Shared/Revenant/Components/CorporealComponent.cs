// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;

namespace Content.Shared.Revenant.Components;

/// <summary>
/// Makes the target solid, visible, and applies a slowdown.
/// Meant to be used in conjunction with statusEffectSystem
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState] // Goob
public sealed partial class CorporealComponent : Component
{
    /// <summary>
    /// The debuff applied when the component is present.
    /// </summary>
    [DataField, AutoNetworkedField] // Goob - view variables gone
    public float MovementSpeedDebuff = 0.3f; // Goobstation change, corporeal makes you much slower.
}
