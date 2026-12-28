// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared.Light.Components;

/// <summary>
/// Filters direct sunlight behind this structure's solid glass fixtures.
/// </summary>
[RegisterComponent]
public sealed partial class SunlightTransmissionComponent : Component
{
    /// <summary>
    /// Per-channel transmission at normal incidence through the narrowest part of the pane.
    /// </summary>
    [DataField]
    public Color Transmission = Color.White;
}
