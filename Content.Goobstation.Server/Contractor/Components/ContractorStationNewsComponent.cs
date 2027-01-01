// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Server.Contractor.Systems;

namespace Content.Goobstation.Server.Contractor.Components;

/// <summary>
/// Remembers which one-time stories about contractors were already published on a station.
/// </summary>
[RegisterComponent, Access(typeof(ContractorNewsSystem))]
public sealed partial class ContractorStationNewsComponent : Component
{
    /// <summary>
    /// Whether the crew already knows about the resignation caused by a contractor who completed everything.
    /// </summary>
    [DataField]
    public bool ResignationPublished;
}
