#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared._Shitmed.Medical.Surgery.Steps.Parts;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Systems;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle;
using Content.Shared.FixedPoint;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Shitmed.Surgery;

[TestFixture]
public sealed class SurgeryStepTest : InteractionTest
{
    // What if we actually tested the surgery system? :clueless:
    // i LOVE WOUNDMED!!!!!!11!!!!!!!

    protected override string PlayerPrototype => "MobHuman";

    private const string Tool = "OmnimedTool";
    private const int MaxSteps = 25;

    private async Task SetupPatient()
    {
        await AddAtmosphere();
        await AddGravity();
        var table = await Spawn("OperatingTable", TargetCoords);
        await SpawnTarget("MobHuman", TargetCoords);
        await Server.WaitPost(() =>
        {
            Assert.That(SEntMan.System<SharedBuckleSystem>().TryBuckle(STarget!.Value, SPlayer, ToServer(table)), Is.True);
        });
        await PlaceInHands(Tool);
        await OpenSurgeryUi();
    }

    private async Task OpenSurgeryUi()
    {
        await Server.WaitPost(() => SUiSys.OpenUi(STarget!.Value, SurgeryUIKey.Key, SPlayer));
        await RunSeconds(1.5f);
    }

    private EntityUid Part(BodyPartType type)
    {
        return SEntMan.System<SharedBodySystem>().GetBodyChildrenOfType(STarget!.Value, type).First().Id;
    }

    private (string Surgery, string Step)? NextStep(IEntityManager entMan, EntityUid body, EntityUid part, EntityUid user, string surgery)
    {
        var sys = entMan.System<SharedSurgerySystem>();
        if (sys.GetNextStep(body, part, sys.GetSingleton(surgery)!.Value, user) is not { } next)
            return null;

        var id = entMan.GetComponent<MetaDataComponent>(next.Surgery).EntityPrototype!.ID;
        return (id, next.Surgery.Comp.Steps[next.Step]);
    }

    private async Task<(string Surgery, string Step)?> NextStep(EntityUid part, string surgery)
    {
        (string, string)? server = null;
        (string, string)? client = null;
        await Server.WaitPost(() => server = NextStep(SEntMan, STarget!.Value, part, SPlayer, surgery));
        await Client.WaitPost(() => client = NextStep(CEntMan, CTarget!.Value, ToClient(part), CPlayer, surgery));
        Assert.That(client, Is.EqualTo(server), $"Client and server disagree about the next step of {surgery}");
        return server;
    }

    private List<EntProtoId> Choices(EntityUid part)
    {
        Assert.That(SUiSys.TryGetUiState<SurgeryBuiState>(STarget!.Value, SurgeryUIKey.Key, out var state), Is.True);
        return state!.Choices[SEntMan.GetNetEntity(part)];
    }

    private async Task DoStep(EntityUid part, string surgery, string step)
    {
        await SendBui(SurgeryUIKey.Key, new SurgeryStepChosenBuiMsg(SEntMan.GetNetEntity(part), surgery, step, false));
        for (var i = 0; i < 200 && ActiveDoAfters.Any(); i++)
        {
            await RunTicks(10);
        }

        Assert.That(ActiveDoAfters.Any(), Is.False, $"{step} of {surgery} never finished");
        await RunSeconds(1.5f);
    }

    private async Task<List<string>> RunSurgery(EntityUid part, string surgery, float pause = 0f, Func<string, Task>? beforeStep = null)
    {
        var done = new List<string>();
        while (Choices(part).Contains(surgery) && await NextStep(part, surgery) is { } next)
        {
            if (done.Count >= MaxSteps)
                Assert.Fail($"{surgery} never finished, steps done: {string.Join(", ", done)}");

            if (beforeStep != null)
                await beforeStep(next.Step);

            await DoStep(part, next.Surgery, next.Step);
            done.Add(next.Step);

            if (pause > 0f)
                await RunSeconds(pause);
        }

        return done;
    }

    [Test]
    public async Task SlowOrganRemovalKeepsCompletedSteps()
    {
        await SetupPatient();
        var chest = Part(BodyPartType.Chest);

        var steps = await RunSurgery(chest, "SurgeryRemoveHeart", 45f);

        Assert.That(steps, Is.EqualTo(new[]
        {
            "SurgeryStepOpenIncisionScalpel",
            "SurgeryStepRetractSkin",
            "SurgeryStepSawBones",
            "SurgeryStepPriseOpenBones",
            "SurgeryStepClampBleeders",
            "SurgeryStepRemoveOrgan",
        }));
    }

    [Test]
    public async Task OrganReplacementOffersOneSurgeryAtATime()
    {
        await SetupPatient();
        var chest = Part(BodyPartType.Chest);

        await RunSurgery(chest, "SurgeryRemoveHeart");
        Assert.That(Choices(chest), Does.Contain((EntProtoId) "SurgeryInsertHeart"));
        Assert.That(Choices(chest), Does.Not.Contain((EntProtoId) "SurgeryRemoveHeart"));

        await PlaceInHands("OrganHumanHeart");
        await DoStep(chest, "SurgeryInsertHeart", "SurgeryStepInsertHeart");
        Assert.That(Choices(chest), Does.Contain((EntProtoId) "SurgeryInsertHeart"));
        Assert.That(Choices(chest), Does.Not.Contain((EntProtoId) "SurgeryRemoveHeart"));

        await RunSeconds(65f);
        await PlaceInHands(Tool);
        Assert.That(await RunSurgery(chest, "SurgeryInsertHeart"), Is.EqualTo(new[] { "SurgeryStepSealOrganWound" }));
        Assert.That(Choices(chest), Does.Not.Contain((EntProtoId) "SurgeryInsertHeart"));
        Assert.That(Choices(chest), Does.Contain((EntProtoId) "SurgeryRemoveHeart"));
    }

    [Test]
    public async Task StopBleedingCanBeFinished()
    {
        await SetupPatient();
        var chest = Part(BodyPartType.Chest);
        await Server.WaitPost(() => SEntMan.System<WoundSystem>().TryInduceWound(chest, "Slash", 25, out _));
        await RunSeconds(1.5f);

        var steps = await RunSurgery(chest, "SurgeryStopBloodOutput");

        Assert.That(steps[^1], Is.EqualTo("SurgeryStepCloseBloodOutputs"));
        Assert.That(SEntMan.HasComponent<BleedersClampedComponent>(chest), Is.False);
        Assert.That(Choices(chest), Does.Not.Contain((EntProtoId) "SurgeryStopBloodOutput"));
    }

    [Test]
    public async Task TendWoundsFinishesWithBrokenBone()
    {
        await SetupPatient();
        var chest = Part(BodyPartType.Chest);
        await Server.WaitPost(() =>
        {
            var wounds = SEntMan.System<WoundSystem>();
            var trauma = SEntMan.System<TraumaSystem>();
            Assert.That(wounds.TryInduceWound(chest, "Blunt", 40, out var wound), Is.True);
            wounds.TryHaltAllBleeding(chest);

            var woundable = SEntMan.GetComponent<WoundableComponent>(chest);
            var bone = woundable.Bone.ContainedEntities[0];
            trauma.ApplyDamageToBone(bone, 1000, SEntMan.GetComponent<BoneComponent>(bone));
            if (!trauma.HasWoundableTrauma(chest, TraumaSystem.BoneDamage))
                trauma.AddTrauma(bone, (chest, woundable), (wound!.Value.Owner, SEntMan.GetComponent<TraumaInflicterComponent>(wound.Value)), TraumaSystem.BoneDamage, 10);
        });
        await RunSeconds(1.5f);

        var steps = await RunSurgery(chest, "SurgeryTendWoundsBrute");

        Assert.That(steps[^1], Is.EqualTo("SurgeryStepSealTendWound"));
        Assert.That(SEntMan.HasComponent<IncisionOpenComponent>(chest), Is.False);
    }

    [Test]
    public async Task ClientWoundsKeepTheirHolder()
    {
        await SetupPatient();
        var chest = Part(BodyPartType.Chest);
        await Server.WaitPost(() => SEntMan.System<WoundSystem>().TryInduceWound(chest, "Blunt", 20, out _));
        await RunTicks(10);

        await AssertClientHolders(chest, "after networking");

        await Client.WaitPost(() =>
        {
            var container = CEntMan.GetComponent<WoundableComponent>(ToClient(chest)).Wounds!;
            var containers = CEntMan.System<SharedContainerSystem>();
            foreach (var wound in container.ContainedEntities.ToArray())
            {
                containers.Remove(wound, container, false, true);
            }
        });
        await Server.WaitPost(() =>
        {
            var wounds = SEntMan.System<WoundSystem>();
            wounds.TryInduceWound(chest, "Slash", 20, out _);
            wounds.TryHaltAllBleeding(chest);
        });
        await RunTicks(10);
        await AssertClientHolders(chest, "after a mispredicted removal");

        var coords = SEntMan.GetComponent<TransformComponent>(SPlayer).Coordinates;
        await Server.WaitPost(() => Transform.SetCoordinates(SPlayer, coords.Offset(new System.Numerics.Vector2(500, 0))));
        await RunTicks(30);
        await Server.WaitPost(() => Transform.SetCoordinates(SPlayer, coords));
        await RunTicks(30);
        await AssertClientHolders(chest, "after re-entering PVS");
    }

    private async Task AssertClientHolders(EntityUid part, string when)
    {
        await Client.WaitPost(() =>
        {
            var cPart = ToClient(part);
            var wounds = CEntMan.GetComponent<WoundableComponent>(cPart).Wounds!.ContainedEntities;
            Assert.That(wounds, Is.Not.Empty, $"No wounds {when}");
            Assert.That(wounds, Has.Count.EqualTo(SEntMan.GetComponent<WoundableComponent>(part).Wounds!.Count), $"Missing wounds {when}");
            foreach (var wound in wounds)
            {
                var sWound = ToServer(wound);
                Assert.That(CEntMan.GetComponent<BleedInflicterComponent>(wound).IsBleeding,
                    Is.EqualTo(SEntMan.GetComponent<BleedInflicterComponent>(sWound).IsBleeding),
                    $"Wrong bleeding state {when}");
                Assert.That(CEntMan.GetComponent<WoundComponent>(wound).HoldingWoundable, Is.EqualTo(cPart), $"Wrong holder {when}");
            }
        });
    }
}
