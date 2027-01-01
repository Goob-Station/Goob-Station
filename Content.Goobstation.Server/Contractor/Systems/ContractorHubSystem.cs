// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Goobstation.Server.Contractor.Components;
using Content.Goobstation.Shared.Contractor;
using Content.Server.Administration.Logs;
using Content.Server.Bed.Cryostorage;
using Content.Server.Popups;
using Content.Server.Roles;
using Content.Server.Station.Systems;
using Content.Server.Store.Systems;
using Content.Shared.Dataset;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Content.Shared.Mind.Filters;
using Content.Shared.Pinpointer;
using Content.Shared.Random.Helpers;
using Content.Shared.Roles.Jobs;
using JetBrains.Annotations;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Contractor.Systems;

/// <summary>
/// Writes kidnapping contracts for contractors and tracks their progress and rewards.
/// </summary>
public sealed partial class ContractorHubSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ContractorRoleSystem _contractor = default!;
    [Dependency] private CryostorageSystem _cryostorage = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private RoleSystem _role = default!;
    [Dependency] private SharedJobSystem _job = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private StoreSystem _store = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly ProtoId<LocalizedDatasetPrototype> Reasons = "ContractorReasons";

    public override void Initialize()
    {
        base.Initialize();

        InitializeUi();
        InitializeExtraction();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ContractorHubComponent>();
        while (query.MoveNext(out var uid, out var hub))
        {
            CheckExtraction((uid, hub));

            if (hub.OwnerMind == null || _timing.CurTime < hub.NextTargetCheck)
                continue;

            hub.NextTargetCheck = _timing.CurTime + hub.TargetCheckDelay;
            CheckTargets((uid, hub));
        }

        UpdateFlares();
        UpdatePortals();
    }

    /// <summary>
    /// Binds the hub to a contractor and writes contracts for the station they are on.
    /// The contracts that cannot be written yet appear later, once there are targets for them.
    /// </summary>
    /// <param name="ent">The hub.</param>
    /// <param name="mind">Mind of the contractor.</param>
    /// <returns>False if the hub is already in use.</returns>
    [PublicAPI]
    public bool TrySetupHub(Entity<ContractorHubComponent?> ent, EntityUid mind)
    {
        if (!Resolve(ent, ref ent.Comp)
            || ent.Comp.OwnerMind != null
            || !HasComp<MindComponent>(mind))
            return false;

        var hub = new Entity<ContractorHubComponent>(ent, ent.Comp);
        hub.Comp.OwnerMind = mind;
        _contractor.EnsureContractor(mind);

        // Always rolled for a full set, otherwise a single contract would pay for all of them when there are few targets.
        hub.Comp.SpareRewards = RollRewards(hub.Comp.MaxContracts, hub.Comp.RewardVariation);
        WriteMissingContracts(hub, mind);

        hub.Comp.NextTargetCheck = _timing.CurTime + hub.Comp.TargetCheckDelay;
        return true;
    }

    /// <summary>
    /// Accepts a contract and locks its extraction zone. Only one contract can be active at a time.
    /// </summary>
    [PublicAPI]
    public bool TryAcceptContract(
        Entity<ContractorHubComponent?> ent,
        int contractId,
        ProtoId<ContractorDifficultyPrototype> difficulty)
    {
        if (!Resolve(ent, ref ent.Comp)
            || TryGetActiveContract(ent, out _)
            || ent.Comp.Contracts.Find(c => c.Id == contractId) is not { Status: ContractorContractStatus.Available } contract
            || !contract.Zones.ContainsKey(difficulty))
            return false;

        contract.Status = ContractorContractStatus.Active;
        contract.ChosenDifficulty = difficulty;
        UpdateUi((ent, ent.Comp));
        return true;
    }

    /// <summary>
    /// Gives up on the active contract. It cannot be accepted again and is not replaced.
    /// </summary>
    [PublicAPI]
    public bool TryAbandonContract(Entity<ContractorHubComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp) || !TryGetActiveContract(ent, out var contract))
            return false;

        contract.Status = ContractorContractStatus.Failed;
        StopExtraction((ent, ent.Comp));
        UpdateUi((ent, ent.Comp));
        return true;
    }

    /// <summary>
    /// Completes the active contract and credits its rewards to the hub.
    /// </summary>
    /// <param name="ent">The hub.</param>
    /// <param name="targetDead">Whether the target was dead when extracted.</param>
    [PublicAPI]
    public bool TryCompleteContract(Entity<ContractorHubComponent?> ent, bool targetDead)
    {
        if (!Resolve(ent, ref ent.Comp)
            || !TryGetActiveContract(ent, out var contract)
            || contract.ChosenDifficulty is not { } difficulty)
            return false;

        var reward = contract.Rewards[difficulty];
        if (targetDead)
            reward = (int) MathF.Ceiling(reward * ent.Comp.DeadTargetMultiplier);

        StopExtraction((ent, ent.Comp));
        contract.Status = ContractorContractStatus.Completed;
        contract.TargetExtractedDead = targetDead;
        ent.Comp.UnclaimedTelecrystals += reward;

        if (ent.Comp.OwnerMind is { } owner)
            _contractor.RecordExtraction(owner, new ContractorExtractionRecord(contract.TargetName, contract.TargetJob, targetDead, reward));

        var reputation = new Dictionary<string, FixedPoint2>
        {
            { ent.Comp.ReputationCurrency, targetDead ? ent.Comp.ReputationPerDeadTarget : ent.Comp.ReputationPerContract },
        };

        if (!_store.TryAddCurrency(reputation, ent))
            Log.Error($"{ToPrettyString(ent)} has no store that accepts {ent.Comp.ReputationCurrency}.");

        UpdateUi((ent, ent.Comp));
        return true;
    }

    private bool TryGetActiveContract(
        Entity<ContractorHubComponent?> ent,
        [NotNullWhen(true)] out ContractorContract? contract)
    {
        contract = null;
        if (!Resolve(ent, ref ent.Comp))
            return false;

        contract = ent.Comp.Contracts.FirstOrDefault(c => c.Status == ContractorContractStatus.Active);
        return contract != null;
    }

    /// <summary>
    /// Whether the contractor completed the full set of contracts. A failed one spoils the record for good.
    /// </summary>
    /// <param name="ent">The hub.</param>
    [PublicAPI]
    public bool HasCompletedAllContracts(Entity<ContractorHubComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false)
               && ent.Comp.Contracts.Count >= ent.Comp.MaxContracts
               && ent.Comp.Contracts.All(contract => contract.Status == ContractorContractStatus.Completed);
    }

    /// <summary>
    /// Whether an entity stands in the extraction zone of the active contract.
    /// </summary>
    [PublicAPI]
    public bool IsInExtractionZone(Entity<ContractorHubComponent?> ent, EntityUid uid)
    {
        if (!Resolve(ent, ref ent.Comp)
            || !TryGetActiveContract(ent, out var contract)
            || contract.ChosenDifficulty is not { } difficulty)
            return false;

        var center = contract.Zones[difficulty].Coordinates;

        // The grid could have been destroyed since the contract was written.
        return center.IsValid(EntityManager)
               && _transform.InRange(center, Transform(uid).Coordinates, ent.Comp.ExtractionRange);
    }

    private EntityUid? GetOwnerBody(Entity<ContractorHubComponent> ent)
    {
        return CompOrNull<MindComponent>(ent.Comp.OwnerMind)?.OwnedEntity;
    }

    /// <summary>
    /// Gets the current body of a contract's target, dead or alive.
    /// </summary>
    /// <returns>Null if the target left the round.</returns>
    private EntityUid? GetTargetBody(ContractorContract contract)
    {
        // Follow the mind into a new body, for example a clone, but not into a ghost or an animal.
        if (TryComp<MindComponent>(contract.TargetMind, out var mind)
            && mind.OwnedEntity is { } current
            && HasComp<HumanoidAppearanceComponent>(current))
            contract.TargetBody = current;

        if (contract.TargetBody is not { } body || TerminatingOrDeleted(body))
            return null;

        // Bodies in cryostorage are kept on a paused map once their owner leaves the round.
        return _cryostorage.IsInPausedMap(body) ? null : body;
    }

    /// <summary>
    /// Rolls telecrystal rewards for a set of contracts.
    /// Harder zones always pay more, and the total of each difficulty never drops below
    /// <see cref="ContractorDifficultyPrototype.TotalReward"/>.
    /// </summary>
    /// <param name="contracts">Number of contracts.</param>
    /// <param name="variation">Maximum deviation from the average reward, as a fraction.</param>
    /// <returns>Rewards by difficulty for each contract.</returns>
    [PublicAPI]
    public List<Dictionary<ProtoId<ContractorDifficultyPrototype>, int>> RollRewards(int contracts, float variation)
    {
        var rewards = new List<Dictionary<ProtoId<ContractorDifficultyPrototype>, int>>(contracts);
        if (contracts <= 0)
            return rewards;

        for (var i = 0; i < contracts; i++)
        {
            rewards.Add(new());
        }

        var previous = new int[contracts];
        foreach (var difficulty in GetDifficulties())
        {
            var average = (float) difficulty.TotalReward / contracts;
            var total = 0;

            for (var i = 0; i < contracts; i++)
            {
                var rolled = (int) MathF.Ceiling(average * (1f + _random.NextFloat(-variation, variation)));
                previous[i] = Math.Max(rolled, previous[i] + 1);
                total += previous[i];
            }

            if (total < difficulty.TotalReward)
                previous[_random.Next(contracts)] += difficulty.TotalReward - total;

            for (var i = 0; i < contracts; i++)
            {
                rewards[i][difficulty.ID] = previous[i];
            }
        }

        return rewards;
    }

    /// <summary>
    /// Replaces the unfinished contracts whose targets left the round
    /// and writes the missing ones once there are new targets.
    /// </summary>
    private void CheckTargets(Entity<ContractorHubComponent> ent)
    {
        if (ent.Comp.OwnerMind is not { } owner)
            return;

        var changed = false;
        foreach (var contract in ent.Comp.Contracts)
        {
            if (contract.Status == ContractorContractStatus.Unavailable)
            {
                changed |= TryWriteContract(ent, contract, owner);
                continue;
            }

            if (contract.Status is not (ContractorContractStatus.Available or ContractorContractStatus.Active)
                || GetTargetBody(contract) != null)
                continue;

            if (contract.Status == ContractorContractStatus.Active)
            {
                StopExtraction(ent);

                // Cryostorage keeps the body, so the target was not just someone who left the round.
                var destroyed = TerminatingOrDeleted(contract.TargetBody);
                if (destroyed)
                {
                    foreach (var (difficulty, reward) in contract.Rewards.ToArray())
                    {
                        contract.Rewards[difficulty] = (int) MathF.Ceiling(reward * ent.Comp.DestroyedTargetMultiplier);
                    }
                }

                NotifyTargetLost(ent, destroyed);
            }

            // The reward is kept for the next target, only the target and the zones change.
            if (!TryWriteContract(ent, contract, owner))
                contract.Status = ContractorContractStatus.Unavailable;

            changed = true;
        }

        changed |= WriteMissingContracts(ent, owner);

        if (changed)
            UpdateUi(ent);
    }

    /// <summary>
    /// Writes contracts for the spare rewards while there are targets for them.
    /// </summary>
    /// <returns>Whether any contract was written.</returns>
    private bool WriteMissingContracts(Entity<ContractorHubComponent> ent, EntityUid owner)
    {
        // The terminal could have been opened away from the station.
        if (ent.Comp.Station == null && GetOwnerBody(ent) is { } body)
            ent.Comp.Station = _station.GetOwningStation(body);

        var changed = false;
        while (ent.Comp.SpareRewards.Count > 0)
        {
            var contract = new ContractorContract { Rewards = ent.Comp.SpareRewards[0] };
            if (!TryWriteContract(ent, contract, owner))
                break;

            ent.Comp.SpareRewards.RemoveAt(0);
            ent.Comp.Contracts.Add(contract);
            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// Fills a contract with a new target and extraction zones. Does not change it on failure.
    /// </summary>
    private bool TryWriteContract(Entity<ContractorHubComponent> ent, ContractorContract contract, EntityUid owner)
    {
        if (ent.Comp.Station is not { } station || TerminatingOrDeleted(station))
            return false;

        var minds = GetPossibleTargets(owner, ent.Comp.TargetFilters, station);
        minds.RemoveWhere(mind => ent.Comp.UsedTargets.Contains(mind));

        var zones = PickZones(station);
        if (zones.Count == 0 || minds.Count == 0)
            return false;

        var target = _random.Pick(minds);
        if (target.Comp.OwnedEntity is not { } body)
            return false;

        ent.Comp.UsedTargets.Add(target);

        contract.Id = ent.Comp.NextContractId++;
        contract.Status = ContractorContractStatus.Available;
        contract.TargetMind = target;
        contract.TargetBody = body;
        contract.TargetName = target.Comp.CharacterName ?? Name(body);
        contract.TargetJob = _job.MindTryGetJobName(target);
        contract.Reason = _random.Pick(_prototype.Index(Reasons).Values);
        contract.Zones = zones;
        contract.ChosenDifficulty = null;
        return true;
    }

    /// <summary>
    /// Gets the living crew that can be a target.
    /// </summary>
    /// <param name="owner">Mind of the contractor.</param>
    /// <param name="filters">Additional filters.</param>
    /// <param name="station">The station to look at.</param>
    private HashSet<Entity<MindComponent>> GetPossibleTargets(EntityUid owner, List<MindFilter> filters, EntityUid station)
    {
        var minds = _mind.GetAliveHumans(owner);
        _mind.FilterMinds(minds, filters, owner);

        // The pool includes everyone in the game, such as ghost roles and CentComm staff.
        minds.RemoveWhere(mind => mind.Comp.OwnedEntity is not { } owned
                                  || !_job.MindTryGetJob(mind, out _)
                                  || _station.GetOwningStation(owned) != station);
        return minds;
    }

    /// <summary>
    /// Picks a random extraction zone for each difficulty the station has beacons for.
    /// </summary>
    private Dictionary<ProtoId<ContractorDifficultyPrototype>, ContractorExtractionZone> PickZones(EntityUid station)
    {
        var beacons = new List<Entity<NavMapBeaconComponent, TransformComponent>>();
        var query = EntityQueryEnumerator<NavMapBeaconComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var beacon, out var xform))
        {
            if (beacon.Enabled && xform.Anchored && _station.GetOwningStation(uid, xform) == station)
                beacons.Add((uid, beacon, xform));
        }

        var zones = new Dictionary<ProtoId<ContractorDifficultyPrototype>, ContractorExtractionZone>();
        foreach (var difficulty in GetDifficulties())
        {
            var candidates = beacons
                .Where(beacon => Prototype(beacon) is { } proto && difficulty.Beacons.Contains(proto.ID))
                .ToList();

            if (candidates.Count == 0)
                continue;

            var picked = _random.Pick(candidates);
            zones[difficulty.ID] = new ContractorExtractionZone
            {
                Name = string.IsNullOrWhiteSpace(picked.Comp1.Text) ? Name(picked) : picked.Comp1.Text,
                Coordinates = picked.Comp2.Coordinates,
            };
        }

        return zones;
    }

    /// <summary>
    /// Gets all difficulties from the easiest to the hardest.
    /// </summary>
    private IEnumerable<ContractorDifficultyPrototype> GetDifficulties()
    {
        return _prototype.EnumeratePrototypes<ContractorDifficultyPrototype>().OrderBy(difficulty => difficulty.Order);
    }
}
