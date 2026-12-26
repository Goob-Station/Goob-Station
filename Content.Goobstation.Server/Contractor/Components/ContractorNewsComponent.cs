// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Server.Contractor.Systems;

namespace Content.Goobstation.Server.Contractor.Components;

/// <summary>
/// Added to the jail of a contract target. Holds what the press learns about the kidnapping once it is over.
/// </summary>
[RegisterComponent, Access(typeof(ContractorNewsSystem))]
public sealed partial class ContractorNewsComponent : Component
{
    /// <summary>
    /// Station whose crew reads the news.
    /// </summary>
    [DataField]
    public EntityUid? Station;

    /// <summary>
    /// The hub with the contract.
    /// </summary>
    [DataField]
    public EntityUid? Hub;

    /// <summary>
    /// The completed contract. The hub can be gone by the time of the return, so it is kept here.
    /// </summary>
    [DataField]
    public ContractorContract Contract = new();

    /// <summary>
    /// Whether the target is back and the story is out.
    /// </summary>
    [DataField]
    public bool Published;
}
