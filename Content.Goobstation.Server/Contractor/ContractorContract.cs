// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Shared.Contractor;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.Contractor;

/// <summary>
/// A single kidnapping contract offered by a contractor hub.
/// </summary>
[DataDefinition]
public sealed partial class ContractorContract
{
    /// <summary>
    /// Identifies the contract within its hub.
    /// Changes when the target is replaced, so that a stale request cannot hit another target.
    /// </summary>
    [DataField]
    public int Id;

    /// <summary>
    /// Current state of the contract.
    /// </summary>
    [DataField]
    public ContractorContractStatus Status = ContractorContractStatus.Unavailable;

    /// <summary>
    /// Mind of the target.
    /// </summary>
    [DataField]
    public EntityUid? TargetMind;

    /// <summary>
    /// Last known body of the target. A ghosted mind no longer points at its body, so it is stored separately.
    /// </summary>
    [DataField]
    public EntityUid? TargetBody;

    /// <summary>
    /// Name of the target at the moment the contract was written.
    /// </summary>
    [DataField]
    public string TargetName = string.Empty;

    /// <summary>
    /// Localized job title of the target at the moment the contract was written.
    /// </summary>
    [DataField]
    public string TargetJob = string.Empty;

    /// <summary>
    /// Fluff explaining why the Syndicate wants the target.
    /// </summary>
    [DataField]
    public LocId? Reason;

    /// <summary>
    /// Extraction zones to choose from, at most one per difficulty.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<ContractorDifficultyPrototype>, ContractorExtractionZone> Zones = new();

    /// <summary>
    /// Telecrystals paid for a living target at each difficulty.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<ContractorDifficultyPrototype>, int> Rewards = new();

    /// <summary>
    /// The difficulty chosen when the contract was accepted.
    /// </summary>
    [DataField]
    public ProtoId<ContractorDifficultyPrototype>? ChosenDifficulty;

    /// <summary>
    /// Whether the target was dead when extracted.
    /// </summary>
    [DataField]
    public bool TargetExtractedDead;
}

/// <summary>
/// A place where a contract target can be extracted.
/// The position is copied from the beacon, so moving or renaming the beacon later does not affect the contract.
/// </summary>
[DataDefinition]
public sealed partial class ContractorExtractionZone
{
    /// <summary>
    /// Name of the zone as written on station maps.
    /// </summary>
    [DataField]
    public string Name = string.Empty;

    /// <summary>
    /// Center of the zone.
    /// </summary>
    [DataField]
    public EntityCoordinates Coordinates;
}
