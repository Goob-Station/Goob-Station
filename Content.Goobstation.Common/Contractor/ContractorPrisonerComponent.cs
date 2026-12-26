// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Goobstation.Common.Contractor;

/// <summary>
/// Marks a body that is held in a Syndicate jail and will be returned to the station.
/// </summary>
[RegisterComponent]
public sealed partial class ContractorPrisonerComponent : Component
{
    /// <summary>
    /// The entity that keeps track of the sentence.
    /// </summary>
    [DataField]
    public EntityUid Jail;
}
