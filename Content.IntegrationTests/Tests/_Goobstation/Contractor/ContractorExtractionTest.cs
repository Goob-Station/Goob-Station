// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Goobstation.Common.Contractor;
using Content.Goobstation.Server.Contractor;
using Content.Goobstation.Server.Contractor.Components;
using Content.Goobstation.Server.Contractor.Systems;
using Content.Goobstation.Shared.Contractor;
using Content.IntegrationTests.Pair;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server.Destructible;
using Content.Server.Shuttles.Systems;
using Content.Server.Storage.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Cuffs;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Gravity;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.MassMedia.Components;
using Content.Shared.MassMedia.Systems;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Physics;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Client.UserInterface.Controls;
using Robust.Shared;
using Robust.Shared.Containers;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Goobstation.Contractor;

[TestFixture]
[TestOf(typeof(ContractorJailSystem))]
public sealed class ContractorExtractionTest
{
    private const string Uplink = "ContractorTestUplink";
    private static readonly ProtoId<ContractorDifficultyPrototype> Easy = "ContractorEasy";

    // The same as the real ones, but nobody has to wait for minutes.
    [TestPrototypes]
    private const string Prototypes = $@"
- type: entity
  parent: ContractorContractUplink
  id: {Uplink}
  components:
  - type: ContractorHub
    maxContracts: 1
    extractionCallDelay: 0.5
    extractionDuration: 5
    flare: ContractorTestFlare

- type: entity
  parent: ContractorExtractionFlare
  id: ContractorTestFlare
  components:
  - type: ContractorFlare
    openDelay: 0.5
    portal: ContractorTestPortal

- type: entity
  parent: ContractorExtractionPortal
  id: ContractorTestPortal
  components:
  - type: ContractorPortal
    jail: ContractorTestJail

- type: entity
  parent: ContractorJail
  id: ContractorTestJail
  components:
  - type: ContractorJail
    maps:
    - /Maps/_Goobstation/Nonstations/syndicate_jail_cargo.yml
    duration: 4
    arrivalParalyzeTime: 1
    souvenirs:
      id: BalloonSyn

- type: entity
  parent: BaseItem
  id: ContractorTestSmallItem
  components:
  - type: Item
    size: Small

- type: entity
  parent: BaseItem
  id: ContractorTestNormalItem
  components:
  - type: Item
    size: Normal
";

    private sealed class Scene
    {
        public required ContractorHubTest.Setup Setup;
        public required ContractorHubComponent Hub;
        public required ContractorContract Contract;
        public required EntityUid Target;

        /// <summary>
        /// Inside of the zone, but too far away from the portal.
        /// </summary>
        public required EntityCoordinates Aside;
    }

    /// <summary>
    /// A contractor in the middle of the zone with an accepted contract and a target nearby.
    /// </summary>
    private static Scene CreateScene(TestPair pair, Entity<MapGridComponent> grid)
    {
        var server = pair.Server;
        var entMan = server.EntMan;
        var maps = entMan.System<SharedMapSystem>();
        for (var x = -2; x <= 3; x++)
        {
            for (var y = -2; y <= 2; y++)
            {
                maps.SetTile(grid, new Vector2i(x, y), new Tile(1));
            }
        }

        var hubs = entMan.System<ContractorHubSystem>();
        var setup = ContractorHubTest.CreateSetup(entMan, server.ProtoMan, grid, 1, Uplink);
        Assert.That(hubs.TrySetupHub(setup.Hub, setup.Owner));
        Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(setup.OwnerBody, setup.Hub));

        var hub = entMan.GetComponent<ContractorHubComponent>(setup.Hub);
        var contract = hub.Contracts.Single();
        Assert.That(hubs.TryAcceptContract(setup.Hub, contract.Id, Easy));

        var scene = new Scene
        {
            Setup = setup,
            Hub = hub,
            Contract = contract,
            Target = contract.TargetBody!.Value,
            Aside = setup.Center.Offset(new Vector2(2, 0)),
        };
        entMan.System<SharedTransformSystem>().SetCoordinates(scene.Target, scene.Aside);
        return scene;
    }

    private static async Task OpenPortal(TestPair pair, Scene scene)
    {
        await pair.Server.WaitAssertion(() =>
            Assert.That(pair.Server.EntMan.System<ContractorHubSystem>()
                .TryCallExtraction(scene.Setup.Hub, scene.Setup.OwnerBody)));
        await pair.RunSeconds(1.5f);
        Assert.That(pair.Server.EntMan.HasComponent<ContractorPortalComponent>(scene.Hub.Extraction));
    }

    [Test]
    public async Task TargetIsJailedAndReturnedWithBelongings()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();

        var entMan = server.EntMan;
        var hubs = entMan.System<ContractorHubSystem>();
        var inventory = entMan.System<InventorySystem>();
        var hands = entMan.System<SharedHandsSystem>();
        var containers = entMan.System<SharedContainerSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        var implants = entMan.System<SharedSubdermalImplantSystem>();
        var mobs = entMan.System<MobStateSystem>();

        Scene scene = default!;
        EntityUid target = default;
        EntityUid jailMap = default;
        EntityUid uniform = default, boots = default, knife = default, mouse = default, disk = default;
        EntityUid storageImplant = default, mindShield = default, hidden = default;
        var confiscated = new List<EntityUid>();
        var smuggled = new List<EntityUid>();

        await server.WaitAssertion(() =>
        {
            scene = CreateScene(pair, testMap.Grid);
            target = scene.Target;

            EntityUid Wear(string proto, string slot)
            {
                var item = entMan.SpawnEntity(proto, scene.Aside);
                Assert.That(inventory.TryEquip(target, item, slot, silent: true, force: true), $"{proto} in {slot}");
                return item;
            }

            uniform = Wear("ClothingUniformJumpsuitColorGrey", "jumpsuit");
            boots = Wear("ClothingShoesBootsCombatFilled", "shoes");
            var bag = Wear("ClothingBackpack", "back");
            confiscated.Add(bag);
            confiscated.Add(Wear("ClothingOuterHardsuitSyndie", "outerClothing"));
            confiscated.Add(Wear("OxygenTankFilled", "suitstorage"));
            confiscated.Add(Wear("PassengerPDA", "id"));
            confiscated.Add(Wear("Pen", "pocket1"));

            knife = containers.GetAllContainers(boots).SelectMany(c => c.ContainedEntities).First();
            confiscated.Add(knife);

            // A creature must not be locked in the storage and the disk must not leave the station.
            var bagStorage = containers.GetContainer(bag, StorageComponent.ContainerId);
            mouse = entMan.SpawnEntity("MobMouse", scene.Aside);
            Assert.That(containers.Insert(mouse, bagStorage, force: true));
            disk = entMan.SpawnEntity("NukeDisk", scene.Aside);
            Assert.That(containers.Insert(disk, bagStorage, force: true));

            var gun = entMan.SpawnEntity("WeaponPistolViper", scene.Aside);
            Assert.That(hands.TryPickupAnyHand(target, gun, checkActionBlocker: false));
            confiscated.Add(gun);

            storageImplant = implants.AddImplant(target, "StorageImplant")!.Value;
            mindShield = implants.AddImplant(target, "MindShieldImplant")!.Value;
            hidden = entMan.SpawnEntity("Pen", scene.Aside);
            Assert.That(containers.Insert(hidden, containers.GetContainer(storageImplant, StorageComponent.ContainerId), force: true));
        });

        await OpenPortal(pair, scene);

        await server.WaitAssertion(() =>
        {
            // The contractor stands right in the portal and the target is not there yet.
            Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(scene.Setup.OwnerBody), Is.False);
            Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(target), Is.False);
            Assert.That(hubs.TryCallExtraction(scene.Setup.Hub, scene.Setup.OwnerBody), Is.False, "Already called.");

            transform.SetCoordinates(target, scene.Setup.Center);
        });
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(scene.Contract.Status, Is.EqualTo(ContractorContractStatus.Completed));
            Assert.That(scene.Contract.TargetExtractedDead, Is.False);
            Assert.That(scene.Hub.UnclaimedTelecrystals, Is.EqualTo(scene.Contract.Rewards[Easy]));
            Assert.That(scene.Hub.Extraction, Is.Null);
            Assert.That(entMan.Count<ContractorPortalComponent>(), Is.Zero);
            Assert.That(entMan.Count<ContractorFlareComponent>(), Is.Zero);

            jailMap = entMan.GetComponent<TransformComponent>(target).MapUid!.Value;
            Assert.That(jailMap, Is.Not.EqualTo(testMap.MapUid));
            Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(target));
            Assert.That(entMan.GetComponent<TransformComponent>(scene.Setup.OwnerBody).MapUid, Is.EqualTo(testMap.MapUid));

            // Only the clothes are left.
            var worn = new List<EntityUid>();
            var slots = inventory.GetSlotEnumerator(target);
            while (slots.NextItem(out var item))
            {
                worn.Add(item);
            }

            Assert.That(worn, Is.EquivalentTo(new[] { uniform, boots }));
            Assert.That(hands.EnumerateHeld(target), Is.Empty);
            Assert.That(entMan.GetComponent<ImplantedComponent>(target).ImplantContainer.ContainedEntities,
                Is.EquivalentTo(new[] { mindShield }));

            foreach (var item in confiscated.Append(storageImplant).Append(hidden))
            {
                Assert.That(entMan.EntityExists(item));
                Assert.That(entMan.GetComponent<MetaDataComponent>(item).EntityPaused, $"{entMan.ToPrettyString(item)}");
            }

            foreach (var left in new[] { mouse, disk })
            {
                Assert.That(entMan.GetComponent<TransformComponent>(left).MapUid, Is.EqualTo(testMap.MapUid));
                Assert.That(containers.IsEntityInContainer(left), Is.False);
            }

            // The prisoner hides their boots in a crate, they must not be lost together with the jail.
            Assert.That(inventory.TryUnequip(target, "shoes", force: true));
            var hidingPlace = EntityUid.Invalid;
            var storages = entMan.EntityQueryEnumerator<EntityStorageComponent, TransformComponent>();
            while (storages.MoveNext(out var uid, out _, out var storageXform))
            {
                if (storageXform.MapUid == jailMap)
                    hidingPlace = uid;
            }

            // They also try to smuggle out a shard and a knife that were not there when the jail was loaded.
            var bootSlot = containers.GetAllContainers(boots).First(c => c is ContainerSlot { ContainedEntity: null });
            var smuggledKnife = entMan.SpawnEntity("CombatKnife", entMan.GetComponent<TransformComponent>(target).Coordinates);
            Assert.That(containers.Insert(smuggledKnife, bootSlot, force: true));
            var shard = entMan.SpawnEntity("ShardGlass", entMan.GetComponent<TransformComponent>(target).Coordinates);
            smuggled.Add(smuggledKnife);
            smuggled.Add(shard);

            // Crates of the jail are empty.
            Assert.That(entMan.GetComponent<EntityStorageComponent>(hidingPlace).Contents.ContainedEntities, Is.Empty);
            Assert.That(entMan.System<EntityStorageSystem>().Insert(boots, hidingPlace));
        });

        await pair.RunSeconds(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(target), Is.False);
            Assert.That(entMan.EntityExists(jailMap), Is.False);
            Assert.That(entMan.Count<ContractorJailComponent>(), Is.Zero);
            Assert.That(mobs.IsAlive(target));

            var xform = entMan.GetComponent<TransformComponent>(target);
            Assert.That(xform.MapUid, Is.EqualTo(testMap.MapUid));
            var closet = xform.ParentUid;
            Assert.That(entMan.HasComponent<EntityStorageComponent>(closet));
            Assert.That(transform.InRange(entMan.GetComponent<TransformComponent>(closet).Coordinates,
                scene.Setup.Center,
                scene.Hub.ExtractionRange));

            // Everything is back, except for what was left at the portal.
            foreach (var item in confiscated.Append(boots))
            {
                Assert.That(entMan.EntityExists(item));
                Assert.That(entMan.GetComponent<TransformComponent>(item).ParentUid, Is.EqualTo(closet), $"{entMan.ToPrettyString(item)}");
                Assert.That(entMan.GetComponent<MetaDataComponent>(item).EntityPaused, Is.False);
            }

            Assert.That(entMan.GetComponent<ImplantedComponent>(target).ImplantContainer.ContainedEntities,
                Is.EquivalentTo(new[] { mindShield, storageImplant }));
            Assert.That(entMan.GetComponent<TransformComponent>(hidden).ParentUid, Is.EqualTo(storageImplant));
            Assert.That(inventory.TryGetSlotEntity(target, "jumpsuit", out var worn) && worn == uniform);

            foreach (var item in smuggled)
            {
                Assert.That(entMan.EntityExists(item), Is.False, "Left the jail.");
            }

            // The furniture and the leftovers stay in the jail, but there is a souvenir.
            var contents = entMan.GetComponent<EntityStorageComponent>(closet).Contents.ContainedEntities;
            Assert.That(contents, Has.Count.EqualTo(confiscated.Count + 3));
            Assert.That(contents.Count(e => entMan.GetComponent<MetaDataComponent>(e).EntityPrototype?.ID == "BalloonSyn"), Is.EqualTo(1));

            // The press knows about the kidnapping and about the only contract being completed.
            var articles = entMan.GetComponent<StationNewsComponent>(scene.Hub.Station!.Value).Articles;
            Assert.That(articles, Has.Count.EqualTo(2));
            Assert.That(articles[0].Content, Does.Contain("T. C."));
            Assert.That(articles[0].Content, Does.Not.Contain(scene.Contract.TargetName));
            Assert.That(articles[0].Content, Does.Contain(scene.Contract.TargetJob));
            foreach (var article in articles)
            {
                // Longer titles are cut.
                Assert.That(article.Title, Has.Length.LessThanOrEqualTo(SharedNewsSystem.MaxTitleLength));
                Assert.That(FormattedMessage.TryFromMarkup(article.Content, out _), article.Content);
            }
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// The clients of both the contractor and the target have to survive the whole kidnapping.
    /// They already know the belongings when these are put away.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ClientSeesKidnapping(bool asTarget)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var testMap = await pair.CreateTestMap();
        var entMan = server.EntMan;
        Scene scene = default!;

        // Turned off in tests by default, but a real server only sends what a player is able to see.
        await server.WaitPost(() => server.CfgMan.SetCVar(CVars.NetPVS, true));

        await server.WaitAssertion(() =>
        {
            scene = CreateScene(pair, testMap.Grid);
            var inventory = entMan.System<InventorySystem>();
            foreach (var (proto, slot) in new[]
                     {
                         ("ClothingUniformJumpsuitColorGrey", "jumpsuit"),
                         ("ClothingShoesBootsCombatFilled", "shoes"),
                         ("ClothingBackpack", "back"),
                         ("ClothingBeltUtilityFilled", "belt"),
                         ("ClothingOuterHardsuitSyndie", "outerClothing"),
                         ("PassengerPDA", "id"),
                         ("Pen", "pocket1"),
                     })
            {
                var item = entMan.SpawnEntity(proto, scene.Aside);
                Assert.That(inventory.TryEquip(scene.Target, item, slot, silent: true, force: true), $"{proto} in {slot}");
            }

            entMan.System<SharedSubdermalImplantSystem>().AddImplant(scene.Target, "StorageImplant");

            var mind = asTarget ? scene.Contract.TargetMind!.Value : scene.Setup.Owner;
            entMan.System<SharedMindSystem>().SetUserId(mind, pair.Player!.UserId);
        });
        await pair.RunTicksSync(15);

        var player = asTarget ? scene.Target : scene.Setup.OwnerBody;
        Assert.That(pair.Player!.AttachedEntity, Is.EqualTo(player));

        await OpenPortal(pair, scene);

        // The way a player does it.
        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.System<PullingSystem>().TryStartPull(scene.Setup.OwnerBody, scene.Target));
            entMan.System<SharedTransformSystem>().SetCoordinates(scene.Target, scene.Setup.Center);
        });
        await pair.RunSeconds(1);

        async Task CheckClient(bool prisoner)
        {
            await server.WaitAssertion(() =>
                Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(scene.Target), Is.EqualTo(prisoner)));
            await client.WaitAssertion(() =>
            {
                Assert.That(client.Session?.Status, Is.EqualTo(SessionStatus.InGame));
                Assert.That(client.AttachedEntity, Is.EqualTo(pair.ToClientUid(player)));

                var onServer = entMan.GetComponent<TransformComponent>(player);
                var onClient = client.EntMan.GetComponent<TransformComponent>(client.AttachedEntity!.Value);
                Assert.That(client.EntMan.GetNetEntity(onClient.ParentUid), Is.EqualTo(entMan.GetNetEntity(onServer.ParentUid)));
            });
        }

        await CheckClient(true);
        await pair.RunSeconds(5);
        await CheckClient(false);

        await server.WaitPost(() => server.CfgMan.SetCVar(CVars.NetPVS, false));
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A corpse at rest does not collide with anything, and the hub does not have to exist for the return.
    /// </summary>
    [Test]
    public async Task CorpseIsTakenAndReturnedWithoutHub()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entMan = server.EntMan;
        var mobs = entMan.System<MobStateSystem>();
        Scene scene = default!;
        EntityUid cuffs = default;

        await server.WaitAssertion(() =>
        {
            scene = CreateScene(pair, testMap.Grid);
            cuffs = entMan.SpawnEntity("Handcuffs", scene.Aside);
            var cuffable = entMan.System<SharedCuffableSystem>();
            Assert.That(cuffable.TryAddNewCuffs(scene.Target, scene.Setup.OwnerBody, cuffs));

            mobs.ChangeMobState(scene.Target, MobState.Dead);
            entMan.System<SharedTransformSystem>().SetCoordinates(scene.Target, scene.Setup.Center);
        });

        // Let the body fall asleep.
        await pair.RunSeconds(2);
        await server.WaitAssertion(() =>
            Assert.That(entMan.System<ContractorHubSystem>()
                .TryCallExtraction(scene.Setup.Hub, scene.Setup.OwnerBody)));
        await pair.RunSeconds(1.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(scene.Target));
            Assert.That(scene.Contract.TargetExtractedDead);
            var reward = (int) MathF.Ceiling(scene.Contract.Rewards[Easy] * scene.Hub.DeadTargetMultiplier);
            Assert.That(scene.Hub.UnclaimedTelecrystals, Is.EqualTo(reward));
            Assert.That(entMan.GetComponent<CuffableComponent>(scene.Target).CuffedHandCount, Is.Zero);
            Assert.That(entMan.GetComponent<TransformComponent>(cuffs).MapUid, Is.EqualTo(testMap.MapUid));

            entMan.DeleteEntity(scene.Setup.Hub);
        });

        await pair.RunSeconds(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<TransformComponent>(scene.Target).MapUid, Is.EqualTo(testMap.MapUid));
            Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(scene.Target), Is.False);
            Assert.That(mobs.IsDead(scene.Target), "The jail does not revive.");
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// The belongings come back even if there is nobody left to return.
    /// </summary>
    [Test]
    public async Task BelongingsAreReturnedWithoutBody()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entMan = server.EntMan;
        EntityUid pen = default;
        var hidden = new List<EntityUid>();

        await server.WaitAssertion(() =>
        {
            // The only tile is occupied, so the place of the portal has to do.
            var center = new EntityCoordinates(testMap.Grid, 0.5f, 0.5f);
            var body = entMan.SpawnEntity("MobHuman", center);
            entMan.SpawnEntity("MobHuman", center);
            pen = entMan.SpawnEntity("Pen", center);
            Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(body, pen));

            // Fits only if everything stays exactly where it was.
            var implant = entMan.System<SharedSubdermalImplantSystem>().AddImplant(body, "StorageImplant")!.Value;
            var storage = entMan.System<SharedStorageSystem>();
            foreach (var (proto, location) in new[]
                     {
                         ("ContractorTestSmallItem", new ItemStorageLocation(Angle.FromDegrees(90), new Vector2i(0, 0))),
                         ("ContractorTestSmallItem", new ItemStorageLocation(Angle.Zero, new Vector2i(0, 1))),
                         ("ContractorTestNormalItem", new ItemStorageLocation(Angle.Zero, new Vector2i(1, 1))),
                     })
            {
                var item = entMan.SpawnEntity(proto, center);
                hidden.Add(item);
                Assert.That(storage.InsertAt(implant, item, location, out _), $"{proto} at {location.Position}");
            }

            // A body bag inside another storage, like a morgue.
            var containers = entMan.System<SharedContainerSystem>();
            var entityStorage = entMan.System<EntityStorageSystem>();
            var bag = entMan.SpawnEntity("BodyBag", center);
            var crate = entMan.SpawnEntity("CrateGenericSteel", center);
            Assert.That(entityStorage.Insert(body, bag));
            Assert.That(containers.Insert(bag, entMan.GetComponent<EntityStorageComponent>(crate).Contents, force: true));

            var jail = entMan.System<ContractorJailSystem>();
            Assert.That(jail.TryImprison(body, "ContractorTestJail", center, center, 5f, null));
            Assert.That(jail.TryImprison(body, "ContractorTestJail", center, center, 5f, null), Is.False);
            Assert.That(entMan.Count<ContractorJailComponent>(), Is.EqualTo(1));
            Assert.That(containers.IsEntityInContainer(body), Is.False);
            Assert.That(hidden.Select(item => entMan.GetComponent<TransformComponent>(item).ParentUid), Is.All.EqualTo(implant));
            Assert.That(entMan.GetComponent<MetaDataComponent>(pen).EntityPaused);
            entMan.DeleteEntity(body);
        });

        await pair.RunSeconds(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.EntityExists(pen));
            var xform = entMan.GetComponent<TransformComponent>(pen);
            Assert.That(xform.MapUid, Is.EqualTo(testMap.MapUid));
            Assert.That(entMan.HasComponent<EntityStorageComponent>(xform.ParentUid));
            foreach (var item in hidden)
            {
                Assert.That(entMan.EntityExists(item));
                Assert.That(entMan.GetComponent<TransformComponent>(item).ParentUid, Is.EqualTo(xform.ParentUid));
            }
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Nobody is taken once the emergency shuttle docks, and those who were taken get a chance to leave.
    /// </summary>
    [Test]
    public async Task EvacuationClosesPortalAndFreesPrisoners()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entMan = server.EntMan;
        Scene scene = default!;
        EntityUid prisoner = default;

        await server.WaitAssertion(() => scene = CreateScene(pair, testMap.Grid));
        await OpenPortal(pair, scene);

        await server.WaitAssertion(() =>
        {
            // The real sentence is much longer than this test.
            prisoner = entMan.SpawnEntity("MobHuman", scene.Setup.Center);
            Assert.That(entMan.System<ContractorJailSystem>()
                .TryImprison(prisoner, "ContractorJail", scene.Setup.Center, scene.Setup.Center, 5f, null));

            SetShuttleArrived(entMan, true);
        });
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(scene.Hub.Extraction, Is.Null);
            Assert.That(entMan.Count<ContractorPortalComponent>(), Is.Zero);
            Assert.That(entMan.System<ContractorHubSystem>()
                .TryCallExtraction(scene.Setup.Hub, scene.Setup.OwnerBody), Is.False);
            Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(prisoner), Is.False);
            Assert.That(entMan.GetComponent<TransformComponent>(prisoner).MapUid, Is.EqualTo(testMap.MapUid));

            // The server is reused by other tests, and nothing resets this between them.
            SetShuttleArrived(entMan, false);
        });

        await pair.CleanReturnAsync();
    }

    private static void SetShuttleArrived(IEntityManager entMan, bool arrived)
    {
        var shuttle = entMan.System<EmergencyShuttleSystem>();
        typeof(EmergencyShuttleSystem).GetProperty(nameof(EmergencyShuttleSystem.EmergencyShuttleArrived))!
            .SetValue(shuttle, arrived);
        Assert.That(shuttle.EmergencyShuttleArrived, Is.EqualTo(arrived));
    }

    [Test]
    public async Task PortalClosesOnTimeAndOnAbandon()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entMan = server.EntMan;
        var hubs = entMan.System<ContractorHubSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        Scene scene = default!;

        await server.WaitAssertion(() =>
        {
            scene = CreateScene(pair, testMap.Grid);

            // Both of them have to be in the zone, and the uplink has to be in hand.
            transform.SetCoordinates(scene.Target, scene.Setup.Center.Offset(new Vector2(scene.Hub.ExtractionRange + 1, 0)));
            Assert.That(hubs.TryCallExtraction(scene.Setup.Hub, scene.Setup.OwnerBody), Is.False);
            transform.SetCoordinates(scene.Target, scene.Aside);

            var hands = entMan.System<SharedHandsSystem>();
            Assert.That(hands.TryDrop(scene.Setup.OwnerBody, scene.Setup.Hub));
            Assert.That(hubs.TryCallExtraction(scene.Setup.Hub, scene.Setup.OwnerBody), Is.False);
            Assert.That(hands.TryPickupAnyHand(scene.Setup.OwnerBody, scene.Setup.Hub));
        });

        await OpenPortal(pair, scene);
        await pair.RunSeconds(5);

        Assert.That(scene.Hub.Extraction, Is.Null);
        Assert.That(entMan.Count<ContractorPortalComponent>(), Is.Zero);
        Assert.That(scene.Contract.Status, Is.EqualTo(ContractorContractStatus.Active));

        // It can be called again. This time something destroys the portal.
        await OpenPortal(pair, scene);
        await server.WaitPost(() => entMan.DeleteEntity(scene.Hub.Extraction));
        await pair.RunTicksSync(5);
        Assert.That(scene.Hub.Extraction, Is.Null);

        await OpenPortal(pair, scene);
        await server.WaitAssertion(() => Assert.That(hubs.TryAbandonContract(scene.Setup.Hub)));
        await pair.RunTicksSync(5);
        Assert.That(entMan.Count<ContractorPortalComponent>(), Is.Zero);

        // Nothing waits for the target anymore.
        await server.WaitPost(() => transform.SetCoordinates(scene.Target, scene.Setup.Center));
        await pair.RunTicksSync(5);
        Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(scene.Target), Is.False);
        Assert.That(scene.Hub.UnclaimedTelecrystals, Is.Zero);

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Everyone has to survive the jail, including those who cannot breathe oxygen or burn in it.
    /// </summary>
    [Test]
    public async Task PrisonersSurviveTheJail()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entMan = server.EntMan;
        var mobs = entMan.System<MobStateSystem>();
        var prisoners = new Dictionary<string, EntityUid>();

        await server.WaitAssertion(() =>
        {
            var center = new EntityCoordinates(testMap.Grid, 0.5f, 0.5f);
            var inventory = entMan.System<InventorySystem>();
            var damageable = entMan.System<DamageableSystem>();
            var bodies = entMan.System<SharedBodySystem>();
            foreach (var species in new[] { "MobHuman", "MobVox", "MobSlimePerson", "MobPlasmaman", "MobIPC" })
            {
                // Contractors are not gentle. How much is deadly depends on the species.
                // Whether a blow takes off the head or destroys the heart is random, and the jail does not cure that.
                EntityUid body;
                var attempts = 0;
                do
                {
                    Assert.That(attempts++, Is.LessThan(50), species);
                    body = entMan.SpawnEntity(species, center);
                    var organs = bodies.GetBodyOrgans(body).Count();
                    var deadly = entMan.System<MobThresholdSystem>().GetThresholdForState(body, MobState.Dead);
                    var damage = new DamageSpecifier(server.ProtoMan.Index<DamageTypePrototype>("Slash"), deadly * 0.07f);
                    for (var i = 0; i < 10; i++)
                    {
                        damageable.TryChangeDamage(body, damage, ignoreResistances: true);
                    }

                    if (bodies.GetBodyOrgans(body).Count() == organs && !mobs.IsDead(body))
                        break;

                    entMan.DeleteEntity(body);
                } while (true);

                prisoners[species] = body;
                if (species == "MobPlasmaman")
                {
                    inventory.SpawnItemInSlot(body, "jumpsuit", "ClothingUniformEnvirosuit", silent: true, force: true);
                    inventory.SpawnItemInSlot(body, "head", "ClothingHeadEnvirohelm", silent: true, force: true);
                    inventory.SpawnItemInSlot(body, "gloves", "ClothingHandsGlovesEnviroglovesWhite", silent: true, force: true);
                }

                Assert.That(entMan.System<ContractorJailSystem>()
                    .TryImprison(body, "ContractorJail", center, center, 5f, null));
                Assert.That(mobs.IsAlive(body), $"{species}: {entMan.GetComponent<DamageableComponent>(body).TotalDamage}");
            }

            // Everyone gets their own cell.
            var maps = prisoners.Values.Select(p => entMan.GetComponent<TransformComponent>(p).MapUid).ToList();
            Assert.That(maps, Is.Unique);

            foreach (var body in prisoners.Values)
            {
                var xform = entMan.GetComponent<TransformComponent>(body);
                Assert.That(entMan.GetComponent<MapComponent>(xform.MapUid!.Value).MapPaused, Is.False);
                Assert.That(entMan.GetComponent<GravityComponent>(xform.GridUid!.Value).Enabled);
            }
        });

        // Almost the whole sentence.
        await pair.RunSeconds(230);

        await server.WaitAssertion(() =>
        {
            var atmosphere = entMan.System<AtmosphereSystem>();
            var respirators = entMan.System<RespiratorSystem>();
            Assert.Multiple(() =>
            {
                foreach (var (species, body) in prisoners)
                {
                    var air = atmosphere.GetContainingMixture(body);
                    Assert.That(air?.GetMoles(Gas.Oxygen) ?? 0f, Is.EqualTo(21.8f).Within(1.5f), species);
                    Assert.That(mobs.IsAlive(body), species);
                    Assert.That(entMan.HasComponent<ContractorPrisonerComponent>(body), species);

                    // Open wounds would slowly kill them.
                    if (entMan.HasComponent<BloodstreamComponent>(body))
                        Assert.That(entMan.System<BloodstreamSystem>().GetBloodLevel(body), Is.GreaterThan(0.95f), species);

                    if (entMan.TryGetComponent<RespiratorComponent>(body, out var respirator))
                        Assert.That(respirators.IsBreathing((body, respirator)), species);
                    if (entMan.TryGetComponent<FlammableComponent>(body, out var flammable))
                        Assert.That(flammable.OnFire, Is.False, species);
                }

                // Those who breathe regular air do not need any equipment.
                var internals = entMan.System<InternalsSystem>();
                Assert.That(internals.AreInternalsWorking(prisoners["MobHuman"]), Is.False);
                Assert.That(internals.AreInternalsWorking(prisoners["MobVox"]));
                Assert.That(internals.AreInternalsWorking(prisoners["MobPlasmaman"]));
            });
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Every variant of the jail has to have a free place for the arrival and no way out,
    /// even if the prisoner destroys everything that can be destroyed.
    /// </summary>
    [Test]
    public async Task JailsAreSecure()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var loader = entMan.System<MapLoaderSystem>();
            var mapSystem = entMan.System<SharedMapSystem>();
            var turf = entMan.System<TurfSystem>();
            var atmosphere = entMan.System<AtmosphereSystem>();
            var prototype = server.ProtoMan.Index<EntityPrototype>("ContractorJail");
            Assert.That(prototype.TryComp<ContractorJailComponent>(out var jail, entMan.ComponentFactory));
            var paths = jail!.Maps;
            Assert.That(paths, Is.Not.Empty);
            Assert.That(paths, Is.Unique);

            Assert.Multiple(() =>
            {
                foreach (var path in paths)
                {
                    var options = DeserializationOptions.Default with { InitializeMaps = true };
                    Assert.That(loader.TryLoadMap(path, out var map, out var grids, options), $"{path}");
                    Assert.That(grids, Has.Count.EqualTo(1), $"{path}");
                    var grid = grids!.Single();

                    var arrival = mapSystem.LocalToTile(grid, grid, new EntityCoordinates(grid, grid.Comp.LocalAABB.Center));
                    var arrivalTile = mapSystem.GetTileRef(grid, grid, arrival);
                    Assert.That(turf.IsTileBlocked(arrivalTile, CollisionGroup.MobMask), Is.False, $"{path}");
                    Assert.That(atmosphere.IsTileMixtureProbablySafe(grid.Owner, map!.Value.Owner, arrival), $"{path}");

                    var visited = new HashSet<Vector2i> { arrival };
                    var queue = new Queue<Vector2i>(visited);
                    while (queue.TryDequeue(out var tile))
                    {
                        Assert.That(turf.IsSpace(mapSystem.GetTileRef(grid, grid, tile)), Is.False, $"{path}: a way out at {tile}");
                        if (turf.IsSpace(mapSystem.GetTileRef(grid, grid, tile)))
                            break;

                        foreach (var direction in DirectionExtensions.AllDirections)
                        {
                            var next = tile + direction.ToIntVec();
                            var blocked = mapSystem.GetAnchoredEntities(grid, grid, next)
                                .Any(e => entMan.HasComponent<AirtightComponent>(e) && !entMan.HasComponent<DestructibleComponent>(e));
                            if (!blocked && visited.Add(next))
                                queue.Enqueue(next);
                        }
                    }

                    entMan.DeleteEntity(map);
                }
            });
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Calls the extraction and claims the reward through the window with a real client.
    /// </summary>
    [Test]
    public async Task WindowCallsExtractionAndPaysReward()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var testMap = await pair.CreateTestMap();
        var entMan = server.EntMan;
        var hands = entMan.System<SharedHandsSystem>();
        var loc = client.ResolveDependency<ILocalizationManager>();
        Scene scene = default!;

        await server.WaitAssertion(() =>
        {
            scene = CreateScene(pair, testMap.Grid);
            entMan.System<SharedMindSystem>().SetUserId(scene.Setup.Owner, pair.Player!.UserId);
        });
        await pair.RunTicksSync(15);
        await ContractorHubTest.UseInHand(pair);

        Button FindButton(string text) => ContractorHubTest.FindControls<Button>(client)
            .First(b => b.VisibleInTree && b.Text == loc.GetString(text));
        bool HasButton(string text) => ContractorHubTest.FindControls<Button>(client)
            .Any(b => b.VisibleInTree && b.Text == loc.GetString(text));

        await client.WaitAssertion(() =>
        {
            Assert.That(HasButton("contractor-hub-ui-claim"), Is.False, "Nothing to claim yet.");
            Assert.That(ContractorHubTest.FindControls<Label>(client).Select(l => l.Text),
                Does.Contain(loc.GetString("contractor-hub-ui-distance-inside")));
        });

        Button button = default!;
        await client.WaitPost(() => button = FindButton("contractor-hub-ui-extract"));
        await ContractorHubTest.Click(pair, button);
        await pair.RunSeconds(1.5f);
        Assert.That(entMan.HasComponent<ContractorPortalComponent>(scene.Hub.Extraction));
        await client.WaitAssertion(() =>
        {
            Assert.That(HasButton("contractor-hub-ui-extract"), Is.False);
            Assert.That(ContractorHubTest.FindControls<RichTextLabel>(client).Select(l => l.GetMessage() ?? string.Empty),
                Has.Some.Contains("0:0"));
        });

        await server.WaitPost(() =>
            entMan.System<SharedTransformSystem>().SetCoordinates(scene.Target, scene.Setup.Center));
        await pair.RunTicksSync(15);

        var reward = scene.Contract.Rewards[Easy];
        Assert.That(scene.Hub.UnclaimedTelecrystals, Is.EqualTo(reward));
        await client.WaitPost(() => button = FindButton("contractor-hub-ui-claim"));
        await ContractorHubTest.Click(pair, button);

        // A modified client can send the message without the button.
        await client.WaitPost(() => client.System<SharedUserInterfaceSystem>()
            .ClientSendUiMessage(pair.ToClientUid(scene.Setup.Hub), ContractorHubUiKey.Key, new ContractorHubClaimMessage()));
        await pair.RunTicksSync(15);

        await server.WaitAssertion(() =>
        {
            Assert.That(scene.Hub.UnclaimedTelecrystals, Is.Zero);
            var stacks = new List<int>();
            var query = entMan.EntityQueryEnumerator<StackComponent>();
            while (query.MoveNext(out _, out var stack))
            {
                if (stack.StackTypeId == "Telecrystal")
                    stacks.Add(stack.Count);
            }

            Assert.That(stacks, Is.EqualTo(new[] { reward }));
            Assert.That(hands.EnumerateHeld(scene.Setup.OwnerBody).Any(entMan.HasComponent<StackComponent>));
        });

        await client.WaitAssertion(() => Assert.That(HasButton("contractor-hub-ui-claim"), Is.False));
        await pair.CleanReturnAsync();
    }
}
