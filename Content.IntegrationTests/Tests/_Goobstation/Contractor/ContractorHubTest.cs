// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Goobstation.Client.Contractor;
using Content.Goobstation.Server.Contractor;
using Content.Goobstation.Server.Contractor.Components;
using Content.Goobstation.Server.Contractor.Systems;
using Content.Goobstation.Shared.Contractor;
using Content.IntegrationTests.Pair;
using Content.Server.Bed.Cryostorage;
using Content.Server.Station.Systems;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.FixedPoint;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.Pinpointer;
using Content.Shared.Roles;
using Content.Shared.Store.Components;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests._Goobstation.Contractor;

[TestFixture]
[TestOf(typeof(ContractorHubSystem))]
public sealed class ContractorHubTest
{
    private const string Station = "ContractorTestStation";
    private const string Uplink = "ContractorContractUplink";
    private const string Reputation = "ContractorReputation";

    private static readonly ProtoId<ContractorDifficultyPrototype> Easy = "ContractorEasy";
    private static readonly ProtoId<ContractorDifficultyPrototype> Medium = "ContractorMedium";
    private static readonly ProtoId<ContractorDifficultyPrototype> Hard = "ContractorHard";

    [TestPrototypes]
    private const string Prototypes = $@"
- type: gameMap
  id: {Station}
  minPlayers: 0
  mapName: {Station}
  mapPath: /Maps/Test/empty.yml
  stations:
    Station:
      mapNameTemplate: {Station}
      stationProto: StandardNanotrasenStation
      components: []
";

    /// <summary>
    /// A small station with one zone per difficulty, a contractor and some crew.
    /// </summary>
    internal sealed class Setup
    {
        public required EntityUid Hub;
        public required EntityUid Owner;
        public required EntityUid OwnerBody;
        public required List<EntityUid> Crew;
        public required EntityCoordinates Center;
        public required Dictionary<string, string> BeaconNames;
    }

    internal static Setup CreateSetup(
        IEntityManager entMan,
        IPrototypeManager protoMan,
        EntityUid grid,
        int crew,
        string uplink = Uplink)
    {
        var stations = entMan.System<StationSystem>();
        var map = protoMan.Index<GameMapPrototype>(Station);
        stations.InitializeNewStation(map.Stations["Station"], new[] { grid }, Station);

        var center = new EntityCoordinates(grid, 0.5f, 0.5f);
        var beaconNames = new Dictionary<string, string>();
        foreach (var beacon in new[] { "Morgue", "Dorms", "Bar", "Bridge" })
        {
            var uid = entMan.SpawnEntity($"DefaultStationBeacon{beacon}", center);
            var xform = entMan.GetComponent<TransformComponent>(uid);
            Assert.That(xform.Anchored || entMan.System<SharedTransformSystem>().AnchorEntity((uid, xform)));
            beaconNames[beacon] = entMan.GetComponent<NavMapBeaconComponent>(uid).Text!;
        }

        var owner = SpawnCrew(entMan, center, "Passenger");
        var setup = new Setup
        {
            Hub = entMan.SpawnEntity(uplink, center),
            Owner = owner.Mind,
            OwnerBody = owner.Body,
            Crew = Enumerable.Range(0, crew).Select(_ => SpawnCrew(entMan, center, "Passenger").Mind).ToList(),
            Center = center,
            BeaconNames = beaconNames,
        };

        // None of these can be a target. The one without a job is like a ghost role.
        SpawnCrew(entMan, center, "Captain");
        SpawnCrew(entMan, center, null);

        return setup;
    }

    internal static (EntityUid Mind, EntityUid Body) SpawnCrew(
        IEntityManager entMan,
        EntityCoordinates coordinates,
        ProtoId<JobPrototype>? job)
    {
        var minds = entMan.System<SharedMindSystem>();
        var body = entMan.SpawnEntity("MobHuman", coordinates);
        var mind = minds.CreateMind(null, "Test Crew");
        minds.TransferTo(mind, body);

        if (job != null)
            entMan.System<SharedRoleSystem>().MindAddJobRole(mind, silent: true, jobPrototype: job);

        return (mind, body);
    }

    [Test]
    public async Task RewardsMeetTotalsAndGrowWithDifficulty()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;

        await server.WaitAssertion(() =>
        {
            var hubs = server.EntMan.System<ContractorHubSystem>();
            var difficulties = server.ProtoMan.EnumeratePrototypes<ContractorDifficultyPrototype>()
                .OrderBy(d => d.Order)
                .ToList();

            Assert.That(difficulties.Select(d => d.Order), Is.Unique);
            Assert.That(hubs.RollRewards(0, 0.25f), Is.Empty);

            // The rewards are random, so roll them many times.
            for (var i = 0; i < 600; i++)
            {
                var count = i % 6 + 1;
                var rewards = hubs.RollRewards(count, 0.25f);
                Assert.That(rewards, Has.Count.EqualTo(count));

                foreach (var difficulty in difficulties)
                {
                    Assert.That(rewards.Sum(r => r[difficulty.ID]), Is.GreaterThanOrEqualTo(difficulty.TotalReward));
                }

                foreach (var reward in rewards)
                {
                    Assert.That(difficulties.Select(d => reward[d.ID]), Is.Ordered.And.Unique);
                }
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ContractsUseValidTargetsAndZones()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var entMan = server.EntMan;
            var hubs = entMan.System<ContractorHubSystem>();
            var setup = CreateSetup(entMan, server.ProtoMan, testMap.Grid, 4);

            Assert.That(hubs.TrySetupHub(setup.Hub, setup.Owner));
            Assert.That(hubs.TrySetupHub(setup.Hub, setup.Owner), Is.False, "A hub can only be set up once.");

            var hub = entMan.GetComponent<ContractorHubComponent>(setup.Hub);

            // Neither the contractor, the captain, the jobless visitor nor the immune passenger are among the targets.
            Assert.That(hub.Contracts.Select(c => c.TargetMind!.Value), Is.EquivalentTo(setup.Crew));
            Assert.That(hub.Contracts.Select(c => c.Id), Is.Unique);

            foreach (var contract in hub.Contracts)
            {
                Assert.Multiple(() =>
                {
                    Assert.That(contract.Status, Is.EqualTo(ContractorContractStatus.Available));
                    Assert.That(contract.Zones.Keys, Is.EquivalentTo(new[] { Easy, Medium, Hard }));
                    // The bridge is not a zone of any difficulty.
                    Assert.That(contract.Zones[Easy].Name, Is.EqualTo(setup.BeaconNames["Morgue"]));
                    Assert.That(contract.Zones[Medium].Name, Is.EqualTo(setup.BeaconNames["Dorms"]));
                    Assert.That(contract.Zones[Hard].Name, Is.EqualTo(setup.BeaconNames["Bar"]));
                    Assert.That(contract.Reason, Is.Not.Null);
                });
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ContractLifecycle()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var entMan = server.EntMan;
            var hubs = entMan.System<ContractorHubSystem>();
            var setup = CreateSetup(entMan, server.ProtoMan, testMap.Grid, 3);
            Assert.That(hubs.TrySetupHub(setup.Hub, setup.Owner));

            var hub = entMan.GetComponent<ContractorHubComponent>(setup.Hub);
            var store = entMan.GetComponent<StoreComponent>(setup.Hub);
            var first = hub.Contracts[0];
            var second = hub.Contracts[1];
            var third = hub.Contracts[2];

            Assert.That(hubs.TryCompleteContract(setup.Hub, false), Is.False, "Nothing is active yet.");
            Assert.That(hubs.IsInExtractionZone(setup.Hub, setup.OwnerBody), Is.False);
            Assert.That(hubs.TryAcceptContract(setup.Hub, -1, Easy), Is.False);

            // A living target pays in full.
            Assert.That(hubs.TryAcceptContract(setup.Hub, first.Id, Hard));
            Assert.That(hubs.TryAcceptContract(setup.Hub, second.Id, Easy), Is.False, "Only one contract at a time.");
            Assert.That(hubs.IsInExtractionZone(setup.Hub, setup.OwnerBody));

            var transform = entMan.System<SharedTransformSystem>();
            transform.SetCoordinates(setup.OwnerBody, setup.Center.Offset(new Vector2(hub.ExtractionRange + 1f, 0f)));
            Assert.That(hubs.IsInExtractionZone(setup.Hub, setup.OwnerBody), Is.False);

            Assert.That(hubs.TryCompleteContract(setup.Hub, false));
            Assert.That(hub.UnclaimedTelecrystals, Is.EqualTo(first.Rewards[Hard]));
            Assert.That(store.Balance[Reputation], Is.EqualTo(FixedPoint2.New(2)));

            // A dead one pays a fraction, rounded up.
            Assert.That(hubs.TryAcceptContract(setup.Hub, first.Id, Hard), Is.False, "Already completed.");
            Assert.That(hubs.TryAcceptContract(setup.Hub, second.Id, Easy));
            Assert.That(hubs.TryCompleteContract(setup.Hub, true));
            var penalized = (int) MathF.Ceiling(second.Rewards[Easy] * hub.DeadTargetMultiplier);
            Assert.That(hub.UnclaimedTelecrystals, Is.EqualTo(first.Rewards[Hard] + penalized));
            Assert.That(store.Balance[Reputation], Is.EqualTo(FixedPoint2.New(3)), "A dead target gives less reputation.");

            // An abandoned one pays nothing and cannot be retried.
            Assert.That(hubs.TryAcceptContract(setup.Hub, third.Id, Medium));
            Assert.That(hubs.TryAbandonContract(setup.Hub));
            Assert.That(third.Status, Is.EqualTo(ContractorContractStatus.Failed));
            Assert.That(hubs.TryAcceptContract(setup.Hub, third.Id, Medium), Is.False);
            Assert.That(hub.UnclaimedTelecrystals, Is.EqualTo(first.Rewards[Hard] + penalized));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task MissingContractsAreWrittenLater()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var entMan = pair.Server.EntMan;
        var testMap = await pair.CreateTestMap();
        var hubs = entMan.System<ContractorHubSystem>();
        Setup setup = default!;
        ContractorHubComponent hub = default!;
        Dictionary<ProtoId<ContractorDifficultyPrototype>, int> rewards = default!;

        await pair.Server.WaitAssertion(() =>
        {
            setup = CreateSetup(entMan, pair.Server.ProtoMan, testMap.Grid, 1);
            Assert.That(hubs.TrySetupHub(setup.Hub, setup.Owner));
            hub = entMan.GetComponent<ContractorHubComponent>(setup.Hub);
            Assert.That(hub.Contracts, Has.Count.EqualTo(1));

            // The only target is gone before anyone else arrives.
            rewards = new(hub.Contracts[0].Rewards);
            entMan.DeleteEntity(hub.Contracts[0].TargetBody);
        });

        await pair.RunSeconds(11);
        await pair.Server.WaitAssertion(() =>
        {
            Assert.That(hub.Contracts.Single().Status, Is.EqualTo(ContractorContractStatus.Unavailable));
            Assert.That(hub.Contracts.Single().Rewards, Is.EquivalentTo(rewards), "The contract was not accepted.");
            for (var i = 0; i < 8; i++)
            {
                SpawnCrew(entMan, setup.Center, "Passenger");
            }
        });

        await pair.RunSeconds(11);
        await pair.Server.WaitAssertion(() =>
        {
            Assert.That(hub.Contracts, Has.Count.EqualTo(hub.MaxContracts));
            Assert.That(hub.Contracts, Has.All.Matches<ContractorContract>(c =>
                c.Status == ContractorContractStatus.Available && c.Rewards.Count == 3));
            Assert.That(hub.Contracts.Select(c => c.TargetMind), Is.Unique);
            Assert.That(hub.Contracts.Select(c => c.Id), Is.Unique);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// The terminal works without targets and off the station, the contracts are written later.
    /// </summary>
    [Test]
    public async Task HubWorksWithoutTargets()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var entMan = pair.Server.EntMan;
        var testMap = await pair.CreateTestMap();
        var hubs = entMan.System<ContractorHubSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        Setup setup = default!;
        ContractorHubComponent hub = default!;

        await pair.Server.WaitAssertion(() =>
        {
            setup = CreateSetup(entMan, pair.Server.ProtoMan, testMap.Grid, 0);
            transform.SetCoordinates(setup.OwnerBody, new EntityCoordinates(testMap.MapUid, 500f, 500f));
            Assert.That(hubs.TrySetupHub(setup.Hub, setup.Owner));

            hub = entMan.GetComponent<ContractorHubComponent>(setup.Hub);
            Assert.That(hub.OwnerMind, Is.EqualTo(setup.Owner));
            Assert.That(hub.Station, Is.Null);
            Assert.That(hub.Contracts, Is.Empty);
            Assert.That(hub.SpareRewards, Has.Count.EqualTo(hub.MaxContracts));
            Assert.That(hubs.HasCompletedAllContracts(setup.Hub), Is.False);

            SpawnCrew(entMan, setup.Center, "Passenger");
        });

        await pair.RunSeconds(11);
        await pair.Server.WaitAssertion(() =>
        {
            Assert.That(hub.Contracts, Is.Empty, "The contractor is not on the station yet.");
            transform.SetCoordinates(setup.OwnerBody, setup.Center);
        });

        await pair.RunSeconds(11);
        await pair.Server.WaitAssertion(() =>
        {
            Assert.That(hub.Contracts.Single().Status, Is.EqualTo(ContractorContractStatus.Available));
            Assert.That(hub.SpareRewards, Has.Count.EqualTo(hub.MaxContracts - 1));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LostTargetIsReplaced()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();

        Setup setup = default!;
        ContractorHubComponent hub = default!;
        ContractorContract contract = default!;
        var oldId = 0;
        var oldRewards = new Dictionary<ProtoId<ContractorDifficultyPrototype>, int>();
        EntityUid replacement = default;

        await server.WaitAssertion(() =>
        {
            var entMan = server.EntMan;
            var hubs = entMan.System<ContractorHubSystem>();
            setup = CreateSetup(entMan, server.ProtoMan, testMap.Grid, 1);
            Assert.That(hubs.TrySetupHub(setup.Hub, setup.Owner));

            hub = entMan.GetComponent<ContractorHubComponent>(setup.Hub);
            contract = hub.Contracts.Single();
            oldId = contract.Id;
            oldRewards = new(contract.Rewards);

            // The only contract does not pay for the whole set.
            foreach (var (difficulty, reward) in contract.Rewards)
            {
                Assert.That(reward, Is.LessThan(server.ProtoMan.Index(difficulty).TotalReward / 2));
            }

            Assert.That(hubs.TryAcceptContract(setup.Hub, contract.Id, Easy));

            replacement = SpawnCrew(entMan, setup.Center, "Passenger").Mind;
            entMan.DeleteEntity(contract.TargetBody);
        });

        await pair.RunSeconds(11);

        await server.WaitAssertion(() =>
        {
            // The new contract has to be accepted again, a request for the old one is not valid.
            Assert.That(contract.TargetMind, Is.EqualTo(replacement));
            Assert.That(contract.Status, Is.EqualTo(ContractorContractStatus.Available));
            Assert.That(contract.Id, Is.Not.EqualTo(oldId));
            foreach (var (difficulty, reward) in oldRewards)
            {
                Assert.That(contract.Rewards[difficulty], Is.EqualTo((int) MathF.Ceiling(reward * 0.5f)), "The body was destroyed.");
            }

            oldRewards = new(contract.Rewards);
            Assert.That(server.EntMan.System<ContractorHubSystem>().TryAcceptContract(setup.Hub, contract.Id, Easy));

            // Cryostorage keeps the body of a player that left the round.
            var entMan = server.EntMan;
            var body = contract.TargetBody!.Value;
            var contained = entMan.AddComponent<CryostorageContainedComponent>(body);
            contained.Cryostorage = entMan.SpawnEntity("CryogenicSleepUnit", setup.Center);
            entMan.System<CryostorageSystem>().HandleEnterCryostorage((body, contained), null);
            Assert.That(entMan.EntityExists(body));
        });

        await pair.RunSeconds(11);

        await server.WaitAssertion(() =>
        {
            Assert.That(contract.Status, Is.EqualTo(ContractorContractStatus.Unavailable));
            Assert.That(contract.Rewards, Is.EquivalentTo(oldRewards), "Leaving the round is not the fault of the contractor.");
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Goes through the window with a real client: using the terminal in hand, login, accepting and abandoning.
    /// </summary>
    [Test]
    public async Task WindowShowsContractsOnlyToOwner()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var testMap = await pair.CreateTestMap();

        var entMan = server.EntMan;
        var ui = entMan.System<SharedUserInterfaceSystem>();
        var roles = entMan.System<SharedRoleSystem>();
        var hands = entMan.System<SharedHandsSystem>();
        var denied = client.ResolveDependency<ILocalizationManager>().GetString("contractor-hub-ui-access-denied");

        Setup setup = default!;
        ContractorHubComponent hub = default!;
        EntityUid mind = default;
        EntityUid body = default;

        await server.WaitAssertion(() =>
        {
            setup = CreateSetup(entMan, server.ProtoMan, testMap.Grid, 2);
            hub = entMan.GetComponent<ContractorHubComponent>(setup.Hub);
            (mind, body) = SpawnPlayer(pair, setup.Center);
            Assert.That(hands.TryPickupAnyHand(body, setup.Hub));
        });
        await pair.RunTicksSync(15);

        // Regular crew cannot log in and does not claim the terminal.
        await UseInHand(pair);
        Assert.That(hub.OwnerMind, Is.Null);
        Assert.That(hub.Contracts, Is.Empty);
        await client.WaitAssertion(() =>
        {
            Assert.That(FindControls<ContractorContractEntry>(client), Is.Empty);
            Assert.That(FindControls<RichTextLabel>(client).Select(l => l.GetMessage()), Does.Contain(denied));
        });

        // Using it again closes the window.
        await UseInHand(pair);
        await client.WaitAssertion(() => Assert.That(FindControls<ContractorHubWindow>(client), Is.Empty));

        await server.WaitPost(() => roles.MindAddRole(mind, "MindRoleTraitor", silent: true));
        await UseInHand(pair);

        Assert.That(hub.OwnerMind, Is.EqualTo(mind));
        Assert.That(hub.Contracts, Is.Not.Empty);

        // Interface states reach every client nearby, so the contracts must not be there.
        await server.WaitAssertion(() =>
            Assert.That(ui.TryGetUiState<BoundUserInterfaceState>(setup.Hub, ContractorHubUiKey.Key, out _), Is.False));

        // The first button of the first contract is its easiest zone.
        var contract = hub.Contracts[0];
        await client.WaitAssertion(() =>
            Assert.That(FindControls<ContractorContractEntry>(client), Has.Count.EqualTo(hub.Contracts.Count)));
        await ConfirmFirstButton(pair);
        Assert.That(contract.Status, Is.EqualTo(ContractorContractStatus.Active));
        Assert.That(contract.ChosenDifficulty, Is.EqualTo(Easy));

        // The active contract is on top and can only be abandoned.
        await ConfirmFirstButton(pair);
        Assert.That(contract.Status, Is.EqualTo(ContractorContractStatus.Failed));

        // Another traitor steals the terminal.
        await UseInHand(pair);
        await server.WaitAssertion(() =>
        {
            Assert.That(hands.TryDrop(body, setup.Hub));
            var (thief, thiefBody) = SpawnPlayer(pair, setup.Center);
            roles.MindAddRole(thief, "MindRoleTraitor", silent: true);
            Assert.That(hands.TryPickupAnyHand(thiefBody, setup.Hub));
        });
        await pair.RunTicksSync(15);
        await UseInHand(pair);

        var other = hub.Contracts[1];
        await client.WaitAssertion(() =>
        {
            Assert.That(FindControls<ContractorContractEntry>(client), Is.Empty);
            Assert.That(FindControls<RichTextLabel>(client).Select(l => l.GetMessage()), Does.Contain(denied));

            // The window has no buttons for them, but a modified client can still send the message.
            client.System<SharedUserInterfaceSystem>()
                .ClientSendUiMessage(pair.ToClientUid(setup.Hub),
                    ContractorHubUiKey.Key,
                    new ContractorHubAcceptMessage(other.Id, Easy));
        });
        await pair.RunTicksSync(15);

        Assert.That(hub.OwnerMind, Is.EqualTo(mind));
        Assert.That(other.Status, Is.EqualTo(ContractorContractStatus.Available));

        await pair.CleanReturnAsync();
    }

    internal static (EntityUid Mind, EntityUid Body) SpawnPlayer(TestPair pair, EntityCoordinates coordinates)
    {
        var entMan = pair.Server.EntMan;
        var minds = entMan.System<SharedMindSystem>();
        var body = entMan.SpawnEntity("MobHuman", coordinates);
        var mind = minds.CreateMind(pair.Player!.UserId, "Test Player");
        minds.TransferTo(mind, body);
        return (mind, body);
    }

    /// <summary>
    /// Uses the held item the same way the keybind does, including prediction.
    /// </summary>
    internal static async Task UseInHand(TestPair pair)
    {
        await pair.Client.WaitPost(() => pair.Client.EntMan.RaisePredictiveEvent(new RequestUseInHandEvent()));
        await pair.RunTicksSync(15);
    }

    /// <summary>
    /// Clicks the topmost visible contract button twice, waiting for its cooldown in between.
    /// </summary>
    internal static async Task ConfirmFirstButton(TestPair pair)
    {
        ConfirmButton button = default!;
        await pair.Client.WaitPost(() =>
            button = FindControls<ConfirmButton>(pair.Client).First(b => b.VisibleInTree));

        for (var i = 0; i < 2; i++)
        {
            await Click(pair, button);
            await pair.RunSeconds(0.7f);
        }
    }

    internal static async Task Click(TestPair pair, Control control)
    {
        foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
        {
            var args = new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick,
                state,
                new ScreenCoordinates(control.GlobalPixelPosition + control.PixelSize / 2, control.Window?.Id ?? default),
                default,
                control.Size / 2,
                control.PixelSize / 2);
            await pair.Client.DoGuiEvent(control, args);
            await pair.RunTicksSync(1);
        }
    }

    internal static List<T> FindControls<T>(RobustIntegrationTest.ClientIntegrationInstance client) where T : Control
    {
        return GetDescendants(client.ResolveDependency<IUserInterfaceManager>().WindowRoot).OfType<T>().ToList();
    }

    private static IEnumerable<Control> GetDescendants(Control control)
    {
        return control.Children.SelectMany(child => GetDescendants(child).Prepend(child));
    }
}
