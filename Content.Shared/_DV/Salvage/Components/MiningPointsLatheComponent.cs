// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared._DV.Salvage.Components;

/// <summary>
/// Adds points to <see cref="MiningPointsComponent"/> when making a recipe that has miningPoints set.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState] // Goob
public sealed partial class MiningPointsLatheComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public bool StationSilo; // Goob
}
