// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Server.Contractor.Systems;
using Content.Shared.Roles.Components;

namespace Content.Goobstation.Server.Contractor.Components;

/// <summary>
/// Added to mind role entities to tag that they are a Syndicate contractor and to remember what they did for the round summary.
/// It is kept on the mind, so that losing the contract uplink does not erase it.
/// </summary>
[RegisterComponent, Access(typeof(ContractorRoleSystem))]
public sealed partial class ContractorRoleComponent : BaseMindRoleComponent
{
    /// <summary>
    /// Everyone this contractor kidnapped, in order.
    /// </summary>
    [DataField]
    public List<ContractorExtractionRecord> Extractions = new();
}

/// <summary>
/// A completed contract.
/// </summary>
[DataRecord]
public readonly partial record struct ContractorExtractionRecord(string TargetName, string TargetJob, bool Dead, int Reward);
