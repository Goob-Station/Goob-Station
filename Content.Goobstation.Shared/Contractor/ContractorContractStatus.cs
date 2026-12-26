// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Contractor;

/// <summary>
/// The state of a single kidnapping contract, in the order they are shown to the contractor.
/// </summary>
[Serializable, NetSerializable]
public enum ContractorContractStatus : byte
{
    /// <summary>
    /// The contractor is working on this contract.
    /// </summary>
    Active,

    /// <summary>
    /// The contract can be accepted.
    /// </summary>
    Available,

    /// <summary>
    /// The target was extracted.
    /// </summary>
    Completed,

    /// <summary>
    /// The contractor gave up on the contract.
    /// </summary>
    Failed,

    /// <summary>
    /// The target is gone and nobody could replace them.
    /// </summary>
    Unavailable,
}
