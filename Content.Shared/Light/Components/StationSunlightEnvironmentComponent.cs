// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared.Light.Components;

/// <summary>
/// Identifies station maps that support environment overrides independently of direct sunlight.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class StationSunlightEnvironmentComponent : Component;
