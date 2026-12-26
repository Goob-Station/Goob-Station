// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Server.Contractor.Systems;
using Content.Goobstation.Shared.Contractor;
using Content.Shared.FixedPoint;
using Content.Shared.Mind.Filters;
using Content.Shared.Store;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Server.Contractor.Components;

/// <summary>
/// Stores the contracts and earnings of a single contractor. Lives on the contractor's uplink.
/// It is not networked on purpose: contract targets must not leak to other clients.
/// </summary>
[RegisterComponent, Access(typeof(ContractorHubSystem))]
[AutoGenerateComponentPause]
public sealed partial class ContractorHubComponent : Component
{
    /// <summary>
    /// How many contracts are written for the contractor.
    /// </summary>
    [DataField]
    public int MaxContracts = 6;

    /// <summary>
    /// How much a single reward can deviate from the average one, as a fraction.
    /// </summary>
    [DataField]
    public float RewardVariation = 0.25f;

    /// <summary>
    /// Multiplier of the telecrystal reward for a target extracted dead.
    /// </summary>
    [DataField]
    public float DeadTargetMultiplier = 0.2f;

    /// <summary>
    /// Multiplier of the rewards of an active contract whose target was destroyed.
    /// Otherwise getting rid of a body would pay better than delivering it.
    /// </summary>
    [DataField]
    public float DestroyedTargetMultiplier = 0.5f;

    /// <summary>
    /// Reputation earned for each completed contract.
    /// </summary>
    [DataField]
    public FixedPoint2 ReputationPerContract = 2;

    /// <summary>
    /// Reputation earned for a contract whose target was extracted dead.
    /// </summary>
    [DataField]
    public FixedPoint2 ReputationPerDeadTarget = 1;

    /// <summary>
    /// Store currency that represents reputation.
    /// </summary>
    [DataField]
    public ProtoId<CurrencyPrototype> ReputationCurrency = "ContractorReputation";

    /// <summary>
    /// Distance from the center of an extraction zone that still counts as being inside.
    /// </summary>
    [DataField]
    public float ExtractionRange = 5f;

    /// <summary>
    /// Filters applied to the crew when choosing targets.
    /// </summary>
    [DataField]
    public List<MindFilter> TargetFilters = new();

    /// <summary>
    /// Mind of the contractor. Null until the hub is set up.
    /// </summary>
    [DataField]
    public EntityUid? OwnerMind;

    /// <summary>
    /// The station the contracts are written for.
    /// </summary>
    [DataField]
    public EntityUid? Station;

    /// <summary>
    /// All contracts of the hub.
    /// </summary>
    [DataField]
    public List<ContractorContract> Contracts = new();

    /// <summary>
    /// Rewards for the contracts that could not be written yet because there were not enough targets.
    /// </summary>
    [DataField]
    public List<Dictionary<ProtoId<ContractorDifficultyPrototype>, int>> SpareRewards = new();

    /// <summary>
    /// Minds that already were a target of this hub and must not be offered again.
    /// </summary>
    [DataField]
    public HashSet<EntityUid> UsedTargets = new();

    /// <summary>
    /// Id for the next written contract.
    /// </summary>
    [DataField]
    public int NextContractId;

    /// <summary>
    /// Earned telecrystals that were not claimed yet.
    /// </summary>
    [DataField]
    public int UnclaimedTelecrystals;

    /// <summary>
    /// How often the hub checks that the targets still exist.
    /// </summary>
    [DataField]
    public TimeSpan TargetCheckDelay = TimeSpan.FromSeconds(10);

    /// <summary>
    /// When the next target check happens.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextTargetCheck;

    /// <summary>
    /// How long it takes to send the extraction signal.
    /// </summary>
    [DataField]
    public TimeSpan ExtractionCallDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How much time the contractor has to deliver the target once the flare is lit.
    /// </summary>
    [DataField]
    public TimeSpan ExtractionDuration = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The flare that marks the place for the portal.
    /// </summary>
    [DataField]
    public EntProtoId Flare = "ContractorExtractionFlare";

    /// <summary>
    /// The flare or the portal of the current extraction.
    /// </summary>
    [DataField]
    public EntityUid? Extraction;

    /// <summary>
    /// When the current extraction ends and the portal closes.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ExtractionEndTime;

    /// <summary>
    /// Played to the contractor on good news.
    /// </summary>
    [DataField]
    public SoundSpecifier ConfirmSound = new SoundPathSpecifier("/Audio/Machines/high_tech_confirm.ogg");

    /// <summary>
    /// Played to the contractor on bad news.
    /// </summary>
    [DataField]
    public SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Machines/custom_deny.ogg");

    /// <summary>
    /// Played to the contractor when they claim the telecrystals.
    /// </summary>
    [DataField]
    public SoundSpecifier ClaimSound = new SoundPathSpecifier("/Audio/Effects/kaching.ogg");
}
