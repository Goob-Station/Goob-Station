// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Server.Contractor.Systems;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.Contractor.Components;

/// <summary>
/// A portal to the Syndicate jail that only takes the target of a contract and ignores everyone else.
/// </summary>
[RegisterComponent, Access(typeof(ContractorHubSystem))]
public sealed partial class ContractorPortalComponent : Component
{
    /// <summary>
    /// How close the target has to be. Distance is used instead of collision, because a corpse
    /// at rest does not collide and a target inside a body bag never touches the portal itself.
    /// </summary>
    [DataField]
    public float Range = 0.6f;

    /// <summary>
    /// The jail the target is sent to.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Jail;

    /// <summary>
    /// The hub that called for the extraction.
    /// </summary>
    [DataField]
    public EntityUid? Hub;

}
