// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.FixedPoint;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Contractor;

/// <summary>
/// Key of the contract window on the contractor uplink.
/// </summary>
[Serializable, NetSerializable]
public enum ContractorHubUiKey : byte
{
    Key,
}

/// <summary>
/// Everything a client needs to know about a single contract. The zones are ordered from the easiest to the hardest.
/// </summary>
[Serializable, NetSerializable]
public sealed record ContractorContractInfo(
    int Id,
    ContractorContractStatus Status,
    string TargetName,
    string TargetJob,
    LocId? Reason,
    List<ContractorZoneInfo> Zones,
    ProtoId<ContractorDifficultyPrototype>? ChosenDifficulty,
    bool TargetExtractedDead);

/// <summary>
/// An extraction zone of a contract and the telecrystals it pays.
/// </summary>
[Serializable, NetSerializable]
public sealed record ContractorZoneInfo(ProtoId<ContractorDifficultyPrototype> Difficulty, string Name, int Reward);

/// <summary>
/// Stages of the extraction of a target.
/// </summary>
[Serializable, NetSerializable]
public enum ContractorExtractionPhase : byte
{
    /// <summary>
    /// The extraction was not called yet.
    /// </summary>
    None,

    /// <summary>
    /// The flare is burning and the portal is about to open.
    /// </summary>
    Flare,

    /// <summary>
    /// The portal is open and waits for the target.
    /// </summary>
    Portal,
}

/// <summary>
/// State of the extraction for the active contract. The end time is not used if the extraction was not called.
/// </summary>
[Serializable, NetSerializable]
public sealed record ContractorExtractionInfo(
    ContractorExtractionPhase Phase,
    TimeSpan PhaseEndTime,
    NetCoordinates Zone,
    float ZoneRange);

/// <summary>
/// Sent by the server to the owner of the hub with the current contracts.
/// This is a message and not an interface state, because states are sent to every client nearby.
/// </summary>
[Serializable, NetSerializable]
public sealed class ContractorHubUpdateMessage(
    List<ContractorContractInfo> contracts,
    int maxContracts,
    int unclaimedTelecrystals,
    FixedPoint2 reputation,
    ContractorExtractionInfo? extraction) : BoundUserInterfaceMessage
{
    public readonly List<ContractorContractInfo> Contracts = contracts;

    /// <summary>
    /// How many contracts there will be once there are enough targets.
    /// </summary>
    public readonly int MaxContracts = maxContracts;

    public readonly int UnclaimedTelecrystals = unclaimedTelecrystals;
    public readonly FixedPoint2 Reputation = reputation;

    /// <summary>
    /// Null if there is no active contract.
    /// </summary>
    public readonly ContractorExtractionInfo? Extraction = extraction;
}

/// <summary>
/// Sent by the server when the user has no access to the hub.
/// </summary>
[Serializable, NetSerializable]
public sealed class ContractorHubUnavailableMessage : BoundUserInterfaceMessage;

/// <summary>
/// Sent by the client when the window is opened to get its contents.
/// </summary>
[Serializable, NetSerializable]
public sealed class ContractorHubRequestUpdateMessage : BoundUserInterfaceMessage;

/// <summary>
/// Sent by the client to accept a contract.
/// </summary>
[Serializable, NetSerializable]
public sealed class ContractorHubAcceptMessage(
    int contractId,
    ProtoId<ContractorDifficultyPrototype> difficulty) : BoundUserInterfaceMessage
{
    public readonly int ContractId = contractId;
    public readonly ProtoId<ContractorDifficultyPrototype> Difficulty = difficulty;
}

/// <summary>
/// Sent by the client to give up on the active contract.
/// </summary>
[Serializable, NetSerializable]
public sealed class ContractorHubAbandonMessage(int contractId) : BoundUserInterfaceMessage
{
    public readonly int ContractId = contractId;
}

/// <summary>
/// Sent by the client to call for the extraction of the active contract's target.
/// </summary>
[Serializable, NetSerializable]
public sealed class ContractorHubExtractMessage : BoundUserInterfaceMessage;

/// <summary>
/// Sent by the client to receive the earned telecrystals.
/// </summary>
[Serializable, NetSerializable]
public sealed class ContractorHubClaimMessage : BoundUserInterfaceMessage;
