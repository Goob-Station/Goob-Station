// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Content.Client.Administration.UI;
using Content.Client.Light;
using Content.Client.Light.EntitySystems;
using Content.Client.Power;
using Content.Server.Administration.Managers;
using Content.Server.Doors.Systems;
using Content.Server.Light.EntitySystems;
using Content.Server.Solar.Components;
using Content.Server.Solar.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared.Administration;
using Content.Shared.Light;
using Content.Shared.Solar;
using Content.Shared.Station;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Server.Console;
using Robust.Shared;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;
using ContentCCVars = Content.Shared.CCVar.CCVars;

namespace Content.IntegrationTests.Tests.Station;

// Pair deterministic geometry cases with real server-client lifecycle coverage for snapshots, controls and panel prediction.
[TestFixture]
public sealed class StationSunlightTest
{
    [Test]
    public void EnvelopeSplitsOverlappingEdgesAtTheirIntersection()
    {
        var envelope = SunlightEnvelope.Build([
            new SunlightSegment(0f, 2f, 1, 0),
            new SunlightSegment(0f, 2f, -1, 2),
        ]);
        Assert.That(envelope, Has.Count.EqualTo(2));
        Assert.That(envelope[0].Max, Is.EqualTo(1f));
        Assert.That(envelope[0].At(0.75), Is.EqualTo(0.75));
        Assert.That(envelope[1].Min, Is.EqualTo(1f));
        Assert.That(envelope[1].At(1.25), Is.EqualTo(0.75));

        Span<SunlightEnvelope.ViewSlice> view = stackalloc SunlightEnvelope.ViewSlice[3];
        var count = SunlightEnvelope.GetViewSlices(new Box2(0.25f, -1f, 1.5f, 3f), Matrix3x2.Identity, view);
        var lit = new List<SunlightTrapezoid>();
        SunlightEnvelope.ClipEnvelope(envelope, view[..count], lit);
        Assert.That(lit.Select(strip => strip.MinOffset), Is.EqualTo(new[] { -1f, 0.25f, 1f, 2f }));
        Assert.That(lit.Select(strip => strip.MaxOffset), Is.EqualTo(new[] { 0f, 1f, 1.75f, 3f }));
        Assert.That(lit[1].EndAtMax, Is.EqualTo(1f));
        Assert.That(lit[2].EndAtMax, Is.EqualTo(0.25f));
    }

    [Test]
    public void ObliqueGlassUsesTheActualEntranceAndExitEdges()
    {
        Vector2[] pane = [new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f)];
        var pose = Matrix3x2.CreateRotation(MathF.PI / 4f);
        var strips = new SunlightGlassStrip[SunlightProjectionGeometry.MaxGlassStrips];
        var scratch = new Vector2[SunlightProjectionGeometry.MaxVertices];
        var count = SunlightProjectionGeometry.GetGlassStrips(pane, pose, Vector2.UnitX, 5f, strips, scratch);

        Assert.That(count, Is.EqualTo(2));
        var left = strips[0].Beam;
        var right = strips[1].Beam;
        Assert.That(left.EndOffset, Is.EqualTo(right.ExitOffset));
        Assert.That(left.DepthAt(left.EndOffset), Is.EqualTo(right.ExitDepth).Within(0.0001f));
        Assert.That(left.DepthAt(0f), Is.EqualTo(MathF.Sqrt(0.5f)).Within(0.0001f));
        Assert.That(left.StartChord, Is.EqualTo(0f).Within(0.0001f));
        Assert.That(left.EndChord, Is.EqualTo(MathF.Sqrt(2f)).Within(0.0001f));
        Assert.That(left.EndChord, Is.EqualTo(right.StartChord).Within(0.0001f));
        Assert.That(right.EndChord, Is.EqualTo(0f).Within(0.0001f));
    }

    [Test]
    public void AlmostParallelEdgesDoNotTaperTheEntireJoinedWall()
    {
        Vector2[] wall =
        [
            new(5f, 7f), new(6f, 7f), new(6f, 13f), new(5f, 13f),
        ];
        var strips = new SunlightGlassStrip[SunlightProjectionGeometry.MaxGlassStrips];
        var scratch = new Vector2[SunlightProjectionGeometry.MaxVertices];

        // Direction received by the graphical client at a nominal angle of zero degrees.
        var direction = new Vector2(1f, -4.371139e-8f);
        var count = SunlightProjectionGeometry.GetGlassStrips(wall, Matrix3x2.Identity, direction, 25f, strips, scratch);

        Assert.That(count, Is.EqualTo(1));
        Assert.That(strips[0].Beam.StartChord, Is.EqualTo(1f).Within(0.0001f));
        Assert.That(strips[0].Beam.EndChord, Is.EqualTo(1f).Within(0.0001f));
    }

    [TestCase(20f)]
    [TestCase(45f)]
    [TestCase(70f)]
    public void AdjacentPanesPartitionTheSameOpticalThickness(float angle)
    {
        Vector2[] pane = [new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f)];
        Vector2[] wall = [new(0f, 0f), new(1f, 0f), new(1f, 5f), new(0f, 5f)];
        var direction = Angle.FromDegrees(angle).RotateVec(Vector2.UnitX);
        var strips = new SunlightGlassStrip[SunlightProjectionGeometry.MaxGlassStrips];
        var scratch = new Vector2[SunlightProjectionGeometry.MaxVertices];
        var expected = new float[41];
        var actual = new float[expected.Length];
        Accumulate(wall, Matrix3x2.Identity, expected);
        for (var y = 0; y < 5; y++)
            Accumulate(pane, Matrix3x2.CreateTranslation(0f, y), actual);

        Assert.That(expected.Max(), Is.GreaterThan(0.5f));
        Assert.That(actual.Zip(expected).All(pair => Math.Abs(pair.First - pair.Second) < 0.0001f), Is.True);

        void Accumulate(Vector2[] polygon, Matrix3x2 pose, float[] output)
        {
            var count = SunlightProjectionGeometry.GetGlassStrips(polygon, pose, direction, 10f, strips, scratch);
            for (var i = 0; i < output.Length; i++)
            {
                var offset = -1.13f + i * 0.121f;
                foreach (var strip in strips.AsSpan(0, count))
                {
                    var band = strip.Beam;
                    if (offset < band.ExitOffset || offset >= band.EndOffset)
                        continue;

                    var t = (offset - band.ExitOffset) / (band.EndOffset - band.ExitOffset);
                    output[i] += band.StartChord + (band.EndChord - band.StartChord) * t;
                }
            }
        }
    }

    [Test]
    public void OnlyAdjacentMatchingPanesBecomeOneRun()
    {
        var tint = Color.FromHex("#7B42FF");
        var different = Color.FromHex("#5DEB82");
        var merged = SunlightGlassRuns.Join(
        [
            Pane(0f, 0f, tint),
            Pane(0f, 1f, tint),
            Pane(0f, 2f, different),
            Pane(3f, 0f, tint),
            Pane(3f, 1f, tint),
        ]);

        Assert.That(merged, Has.Length.EqualTo(3));
        var sameColor = merged.Where(pane => pane.Transmission == tint)
            .Select(pane => SunlightProjectionGeometry.Bounds(pane.Points)).ToArray();
        Assert.That(sameColor, Is.EquivalentTo(new[] { new Box2(0f, 0f, 1f, 2f), new Box2(3f, 0f, 4f, 2f) }));
        Assert.That(merged.Count(pane => pane.Transmission == different), Is.EqualTo(1));

        static SunlightProjectionPolygon Pane(float x, float y, Color color)
        {
            return new SunlightProjectionPolygon(
                [new(x, y), new(x + 1f, y), new(x + 1f, y + 1f), new(x, y + 1f)], color);
        }
    }

    [Test]
    public void MaskHistoryRejectsLivePartitionChangesOnTheSameGrid()
    {
        var first = new SunlightProjectionSet(default, [], [], [], 1);
        var second = first with { LivePartition = 2 };
        Assert.That(StationSunlightOverlay.SameProjectionPartition(first, second), Is.False);
        Assert.That(StationSunlightOverlay.SameProjectionPartition(first, first), Is.True);
    }

    [Test]
    public async Task MovingGridContoursAndColoredGlassReachTheClient()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var maps = server.System<SharedMapSystem>();
        var transforms = server.System<SharedTransformSystem>();
        var clientTransforms = client.System<SharedTransformSystem>();
        var sunlight = client.System<PlanetLightSystem>();
        var plasma = Color.FromHex("#7B42FF");
        var uranium = Color.FromHex("#5DEB82");
        Entity<MapGridComponent> shuttle = default;
        EntityUid windoor = default;
        NetEntity netMap = default;
        NetEntity netShuttle = default;

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(ContentCCVars.SunAngularSpeed, 0f);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightPrediction, true);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightGlass, true);
            server.System<PowerSolarSystem>().TowardsSun = Angle.FromDegrees(-90);
            RegisterViewer(pair, map.Grid, new EntityCoordinates(map.Grid, 0.5f, 0.5f));

            shuttle = maps.CreateGridEntity(map.MapId);
            for (var y = 0; y < 7; y++)
                maps.SetTile(shuttle, new Vector2i(0, y), map.Tile.Tile);
            for (var x = 1; x < 3; x++)
                maps.SetTile(shuttle, new Vector2i(x, 0), map.Tile.Tile);
            transforms.SetWorldPosition(shuttle, new Vector2(-6, 0));
            server.EntMan.SpawnAttachedTo("WallSolid", new EntityCoordinates(shuttle, 2.5f, 0.5f));
            windoor = server.EntMan.SpawnAttachedTo("WindoorPlasma", new EntityCoordinates(shuttle, 0.5f, 2.5f));
            server.EntMan.SpawnAttachedTo("UraniumWindow", new EntityCoordinates(shuttle, 0.5f, 4.5f));
            server.EntMan.SpawnAttachedTo("Window", new EntityCoordinates(shuttle, 0.5f, 6.5f));

            var distant = maps.CreateGridEntity(map.MapId);
            maps.SetTile(distant, Vector2i.Zero, map.Tile.Tile);
            transforms.SetWorldPosition(distant, new Vector2(-64, -4));
            server.EntMan.SpawnAttachedTo("PlasmaWindow", new EntityCoordinates(distant, 0.5f, 0.5f));
            netMap = server.EntMan.GetNetEntity(map.MapUid);
            netShuttle = server.EntMan.GetNetEntity(shuttle.Owner);
        });

        await pair.RunTicksSync(16);
        await client.WaitAssertion(() =>
        {
            var snapshot = sunlight.GetStationSunlight()!;
            var region = snapshot.Regions.Single();
            var set = snapshot.GetProjections(netMap)!.Value;
            Assert.That(set.MovingGrids, Does.Contain(netShuttle));
            Assert.That(IsLit(snapshot, region, new Vector2(0.5f, 0.5f)), Is.True);

            var local = set.Groups.Single(group => group.Grid == netShuttle).Polygons;
            Assert.That(local.Any(polygon => polygon.Transmission == plasma), Is.True);
            Assert.That(local.Any(polygon => polygon.Transmission == uranium), Is.True);
            Assert.That(local.Any(polygon => polygon.Transmission == Color.White), Is.True);
            var frozen = set.WorldPolygons.Where(polygon => polygon.Transmission == plasma).ToArray();
            Assert.That(frozen, Is.Not.Empty);
            var beam = frozen[0].GlassBeam!.Value;
            Assert.That(frozen.All(polygon => polygon.Points.All(point => region.Bounds.Enlarged(0.001f).Contains(point))), Is.True);
            Assert.That(frozen.All(polygon => polygon.GlassBeam!.Value.ExitDepth < region.Bounds.Left), Is.True);
            Assert.That(beam.EndOffset - beam.ExitOffset, Is.GreaterThan(0f));
            Assert.That(SunlightProjectionGeometry.Bounds(frozen.SelectMany(polygon => polygon.Points).ToArray()).Height,
                Is.GreaterThan(beam.EndOffset - beam.ExitOffset));
            CheckProjectedWall(snapshot, local, 0f);
        });

        await server.WaitPost(() => transforms.SetLocalRotation(shuttle, Angle.FromDegrees(90)));
        await pair.RunTicksSync(16);
        await client.WaitAssertion(() =>
        {
            var snapshot = sunlight.GetStationSunlight()!;
            var local = snapshot.GetProjections(netMap)!.Value.Groups.Single(group => group.Grid == netShuttle).Polygons;
            CheckProjectedWall(snapshot, local, 2f);
        });

        var doors = server.System<DoorSystem>();
        await server.WaitPost(() => doors.StartOpening(windoor));
        await pair.RunTicksSync(55);
        await server.WaitAssertion(() =>
            Assert.That(server.EntMan.GetComponent<PhysicsComponent>(windoor).CanCollide, Is.False));
        await client.WaitAssertion(() =>
        {
            var set = sunlight.GetStationSunlight()!.GetProjections(netMap)!.Value;
            Assert.That(set.Groups.SelectMany(group => group.Polygons)
                .Count(polygon => polygon.Transmission == plasma), Is.Zero);
            Assert.That(set.WorldPolygons.Any(polygon => polygon.Transmission == plasma), Is.True);
        });

        await pair.CleanReturnAsync();

        void CheckProjectedWall(StationSunlightEvent snapshot, SunlightProjectionPolygon[] local, float expectedBottom)
        {
            CheckVector(snapshot.Direction, Vector2.UnitX);
            var polygon = local.Single(item => item.Transmission == Color.Black);
            var uid = client.EntMan.GetEntity(netShuttle);
            Span<Vector2> projected = stackalloc Vector2[SunlightProjectionGeometry.MaxVertices];
            var count = SunlightProjectionGeometry.Project(polygon.Points, clientTransforms.GetWorldMatrix(uid),
                snapshot.Direction, 10f, projected);
            var bounds = SunlightProjectionGeometry.Bounds(projected[..count]);
            Assert.That(bounds.Bottom, Is.EqualTo(expectedBottom).Within(0.05f));
            Assert.That(bounds.Right, Is.EqualTo(10f).Within(0.001f));
        }
    }

    [Test]
    public async Task SettingSlidersApplyLiveThroughTheAdminMenu()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var admin = server.ResolveDependency<IAdminManager>();
        var console = server.ResolveDependency<IServerConsoleHost>();
        var ui = client.ResolveDependency<IUserInterfaceManager>();
        var player = server.PlayerMan.Sessions.Single();

        await server.WaitPost(() => admin.PromoteHost(player));
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            Assert.That(admin.HasAdminFlag(player, AdminFlags.Server), Is.True);
            console.GetSessionShell(player).ExecuteCommand("sunlightui");
        });
        await pair.RunTicksSync(8);
        await client.WaitAssertion(() =>
        {
            var window = ui.WindowRoot.Children.OfType<StationSunlightWindow>().Single();
            var panel = window.Contents.Children.OfType<ScrollContainer>().Single().Children.OfType<BoxContainer>().Single();
            var speedRow = panel.Children.OfType<BoxContainer>().Single(row =>
                row.Children.OfType<Label>().Any(label => label.Text == Loc.GetString("station-sunlight-speed")));
            speedRow.Children.OfType<Slider>().Single().Value = 1.23f;
            // Exercise environment edits through the same controls an admin uses during a showcase.
            var ambientRow = panel.Children.OfType<BoxContainer>().Single(row =>
                row.Children.OfType<Label>().Any(label => label.Text == Loc.GetString("station-sunlight-ambient")));
            ambientRow.Children.OfType<Slider>().Single().Value = 0.2f;
            var hazeRow = panel.Children.OfType<BoxContainer>().Single(row =>
                row.Children.OfType<Label>().Any(label => label.Text == Loc.GetString("station-sunlight-atmosphere")));
            hazeRow.Children.OfType<Slider>().Single().Value = 0.4f;
            var colors = panel.Children.OfType<ColorSelectorSliders>().ToArray();
            colors[1].OnColorChanged?.Invoke(Color.Blue);
            var color = colors[0];
            Assert.That(color.Color, Is.EqualTo(Color.FromHex("#FFDC82")));
            color.OnColorChanged?.Invoke(Color.Orange);
            window.FlushChanges();
        });
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.CfgMan.GetCVar(ContentCCVars.SunAngularSpeed), Is.EqualTo(1.23f));
            Assert.That(server.CfgMan.GetCVar(ContentCCVars.StationSunlightAmbient), Is.EqualTo(0.2f));
            Assert.That(server.CfgMan.GetCVar(ContentCCVars.StationSunlightAtmosphere), Is.EqualTo(0.4f));
            Assert.That(Color.FromHex(server.CfgMan.GetCVar(ContentCCVars.StationSunlightSkyColor)), Is.EqualTo(Color.Blue));
            Assert.That(Color.FromHex(server.CfgMan.GetCVar(ContentCCVars.StationSunlightColor)), Is.EqualTo(Color.Orange));
        });
        await client.WaitAssertion(() =>
        {
            Assert.That(client.System<PlanetLightSystem>().SunlightColor, Is.EqualTo(Color.Orange.WithAlpha(0.8f)));
            Assert.That(client.CfgMan.GetCVar(ContentCCVars.StationSunlightAmbient), Is.EqualTo(0.2f));
            Assert.That(client.CfgMan.GetCVar(ContentCCVars.StationSunlightAtmosphere), Is.EqualTo(0.4f));
            Assert.That(Color.FromHex(client.CfgMan.GetCVar(ContentCCVars.StationSunlightSkyColor)), Is.EqualTo(Color.Blue));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NarrowWallCastsATrapezoidShadow()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var maps = server.System<SharedMapSystem>();
        var sunlight = pair.Client.System<PlanetLightSystem>();
        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(ContentCCVars.SunAngularSpeed, 0f);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightPrediction, false);
            server.System<PowerSolarSystem>().TowardsSun = Angle.FromDegrees(-90);
            RegisterViewer(pair, map.Grid, new EntityCoordinates(map.Grid, 0.5f, 0.5f));

            var distant = maps.CreateGridEntity(map.MapId);
            maps.SetTile(distant, Vector2i.Zero, map.Tile.Tile);
            server.System<SharedTransformSystem>().SetWorldPosition(distant, new Vector2(-64f, 0.14f));
            server.EntMan.SpawnAttachedTo("WallDirectional", new EntityCoordinates(distant, 0.5f, 0.5f));
        });

        await pair.RunTicksSync(30);
        await pair.Client.WaitAssertion(() =>
        {
            var snapshot = sunlight.GetStationSunlight()!;
            var region = snapshot.Regions.Single();
            Assert.That(IsLit(snapshot, region, new Vector2(0.5f, 0.18f)), Is.False);
            Assert.That(IsLit(snapshot, region, new Vector2(0.5f, 0.10f)), Is.True);
            Assert.That(region.Trapezoids.Any(t => Math.Abs(t.MaxOffset - 0.14f) < 0.001f), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    [NonParallelizable]
    [Explicit("Profile the sunlight envelope and serialized snapshots on a representative map.")]
    public async Task BenchmarkSunlightGeometry(bool rotatedGrids)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = rotatedGrids ? await pair.CreateTestMap() : await pair.LoadTestMap(new ResPath("/Maps/_Goobstation/core.yml"));
        var sunlight = pair.Client.System<PlanetLightSystem>();
        var profiler = server.System<StationSunlightSystem>();
        var serializer = pair.Client.ResolveDependency<IRobustSerializer>();
        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(ContentCCVars.SunAngularSpeed, 0f);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightPrediction, false);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightGlass, false);
            server.System<PowerSolarSystem>().TowardsSun = Angle.FromDegrees(-77);
            RegisterViewer(pair, map.Grid, new EntityCoordinates(map.Grid, map.Grid.Comp.LocalAABB.Center));
            if (rotatedGrids)
            {
                var maps = server.System<SharedMapSystem>();
                var transforms = server.System<SharedTransformSystem>();
                for (var i = 0; i < 4; i++)
                {
                    var grid = maps.CreateGridEntity(map.MapId);
                    transforms.SetWorldPosition(grid, new Vector2(-60 + 15 * i, -17 + 6 * i));
                    transforms.SetLocalRotation(grid, Angle.FromDegrees(-22 + 14 * i));
                    for (var y = 0; y < 30; y++)
                    for (var x = 0; x < 9; x += 4)
                    {
                        maps.SetTile(grid, new Vector2i(x, y), map.Tile.Tile);
                        if (y % 7 != 3)
                            server.EntMan.SpawnAttachedTo("WallSolid", new EntityCoordinates(grid, x + 0.5f, y + 0.5f));
                    }
                }
            }
        });

        await pair.RunTicksSync(36);
        var cpu = new List<double>();
        var bytes = new List<long>();
        for (var sample = 0; sample < 15; sample++)
        {
            await pair.RunTicksSync(14);
            await server.WaitAssertion(() => cpu.Add(profiler.LastSnapshotCpuTime.TotalMilliseconds));
            await pair.Client.WaitAssertion(() =>
            {
                var snapshot = sunlight.GetStationSunlight()!;
                Assert.That(snapshot.Regions, Is.Not.Empty);
                using var stream = new MemoryStream();
                serializer.Serialize(stream, snapshot);
                bytes.Add(stream.Length);
            });
        }

        cpu.Sort();
        bytes.Sort();
        TestContext.Progress.WriteLine(FormattableString.Invariant(
            $"SUNLIGHT {(rotatedGrids ? "rotated" : "core")} median={cpu[7]:F3} ms, p95={cpu[^1]:F3} ms, bytes={bytes[7]}"));

        await pair.CleanReturnAsync();
    }

    private static void RegisterViewer(Content.IntegrationTests.Pair.TestPair pair, EntityUid grid, EntityCoordinates coordinates)
    {
        var server = pair.Server;
        server.System<StationSystem>().InitializeNewStation(new StationConfig
        {
            StationPrototype = "TestStation",
            StationComponentOverrides = new(),
        }, [grid]);
        var viewer = server.EntMan.SpawnAttachedTo(null, coordinates);
        server.EntMan.AddComponent<EyeComponent>(viewer);
        server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), viewer);
    }

    [Test]
    public async Task StructuresOnUnloadedGridsCastShadows()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var maps = server.System<SharedMapSystem>();
        var transform = server.System<SharedTransformSystem>();
        var sunlight = pair.Client.System<PlanetLightSystem>();

        Entity<MapGridComponent> blockerGrid = default;
        EntityUid wall = default;
        EntityUid shutter = default;
        NetEntity netMap = default;
        NetEntity netWall = default;

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CVars.NetPVS, true);
            server.CfgMan.SetCVar(ContentCCVars.SunAngularSpeed, 0f);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightPrediction, false);
            var solar = server.System<PowerSolarSystem>();
            solar.TowardsSun = Angle.FromDegrees(-90);

            server.System<StationSystem>().InitializeNewStation(new StationConfig
            {
                StationPrototype = "TestStation",
                StationComponentOverrides = new(),
            }, [map.Grid.Owner]);

            var player = server.EntMan.SpawnAttachedTo(null, new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            server.EntMan.AddComponent<EyeComponent>(player);
            server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), player);

            blockerGrid = maps.CreateGridEntity(map.MapId);
            maps.SetTile(blockerGrid, Vector2i.Zero, map.Tile.Tile);
            transform.SetWorldPosition(blockerGrid, new Vector2(-64f, 0f));
            wall = server.EntMan.SpawnAttachedTo("WallSolid", new EntityCoordinates(blockerGrid, 0.5f, 0.5f));
            netMap = server.EntMan.GetNetEntity(map.MapUid);
            netWall = server.EntMan.GetNetEntity(wall);
        });

        await pair.RunTicksSync(35);
        await pair.Client.WaitAssertion(() =>
        {
            Assert.That(pair.Client.EntMan.TryGetEntity(netWall, out _), Is.False);
            var snapshot = sunlight.GetStationSunlight();
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot!.Direction.X, Is.EqualTo(1f).Within(0.001f));
            var region = snapshot.Regions.Single(region => region.Map == netMap);
            Assert.That(IsLit(snapshot, region, new Vector2(0.5f, 0.5f)), Is.False);
            Assert.That(IsLit(snapshot, region, new Vector2(0.5f, 1.5f)), Is.True);
        });

        var blocker = wall;
        var blockers = new[]
        {
            ("Window", true), ("ComputerSolarControl", true), ("CircuitImprinter", true),
            ("WallDimension", false), ("ShuttersNormal", false),
        };
        foreach (var (prototype, transmitsLight) in blockers)
        {
            await server.WaitPost(() =>
            {
                server.EntMan.DeleteEntity(blocker);
                blocker = server.EntMan.SpawnAttachedTo(prototype, new EntityCoordinates(blockerGrid, 0.5f, 0.5f));
            });

            await pair.RunTicksSync(24);
            await CheckLight(transmitsLight);
        }

        await server.WaitPost(() =>
        {
            server.EntMan.DeleteEntity(blocker);
            shutter = server.EntMan.SpawnAttachedTo("Airlock", new EntityCoordinates(blockerGrid, 0.5f, 0.5f));
        });
        await pair.RunTicksSync(24);
        await CheckLight(false);

        var doors = server.System<DoorSystem>();
        await server.WaitPost(() => doors.StartOpening(shutter));
        await pair.RunTicksSync(60);
        await CheckLight(true);

        await server.WaitPost(() => doors.StartClosing(shutter));
        await pair.RunTicksSync(60);
        await CheckLight(false);

        await server.WaitPost(() =>
        {
            var camera = server.EntMan.SpawnAttachedTo(null, new EntityCoordinates(map.MapUid, -10f, 0.5f));
            server.System<SharedViewSubscriberSystem>().AddViewSubscriber(camera, server.PlayerMan.Sessions.Single());
        });
        await pair.RunTicksSync(24);
        await pair.Client.WaitAssertion(() =>
        {
            var snapshot = sunlight.GetStationSunlight()!;
            var regions = snapshot.Regions.Where(region => region.Map == netMap).ToArray();
            Assert.That(regions, Has.Length.EqualTo(2));
            Assert.That(regions[0].Bounds.Left, Is.GreaterThan(regions[1].Bounds.Left));
            foreach (var region in regions)
                Assert.That(IsLit(snapshot, region, new Vector2(0.5f, 0.5f)), Is.False);
        });

        await server.WaitPost(() => server.CfgMan.SetCVar(ContentCCVars.SunAngularSpeed, 30f));
        var samples = new HashSet<StationSunlightEvent>();
        for (var i = 0; i < 15; i++)
        {
            await pair.RunTicksSync(2);
            await pair.Client.WaitAssertion(() => samples.Add(sunlight.GetStationSunlight()!));
        }
        Assert.That(samples.Count, Is.GreaterThanOrEqualTo(4));
        await pair.Client.WaitAssertion(() =>
        {
            Assert.That(sunlight.GetStationSunlight()!.Direction.Y, Is.GreaterThan(0.1f));
        });

        var overlays = pair.Client.ResolveDependency<IOverlayManager>();
        var prototypes = pair.Client.ResolveDependency<IPrototypeManager>();
        var shaderId = new ProtoId<ShaderPrototype>("StationSunlightComposite");
        var transmissionId = new ProtoId<ShaderPrototype>("StationSunlightTransmission");
        await pair.Client.WaitAssertion(() =>
        {
            Assert.That(overlays.HasOverlay<StationSunlightOverlay>(), Is.True);
            using var composite = prototypes.Index(shaderId).InstanceUnique();
            Assert.That(prototypes.Index(transmissionId).Instance(), Is.Not.Null);
        });

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightTemporal, false);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightRenderScale, 0.5f);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightFrames, 4);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightFadeMs, 50);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightDelayMs, 150);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightBlurRadius, 1f);
        });
        await pair.RunTicksSync(24);
        await pair.Client.WaitAssertion(() =>
        {
            Assert.That(pair.Client.CfgMan.GetCVar(ContentCCVars.StationSunlightTemporal), Is.False);
            Assert.That(sunlight.SunlightRenderScale, Is.EqualTo(0.5f));
            Assert.That(pair.Client.CfgMan.GetCVar(ContentCCVars.StationSunlightFrames), Is.EqualTo(4));
            Assert.That(pair.Client.CfgMan.GetCVar(ContentCCVars.StationSunlightFadeMs), Is.EqualTo(50));
            Assert.That(pair.Client.CfgMan.GetCVar(ContentCCVars.StationSunlightDelayMs), Is.EqualTo(150));
            Assert.That(sunlight.SunlightBlurRadius, Is.EqualTo(1f));
            var latest = sunlight.GetStationSunlight()!;
            var blend = new PlanetLightSystem.SunlightBlendSample[PlanetLightSystem.MaxBlendSamples];
            Assert.That(sunlight.GetSunlightBlend(latest, blend), Is.EqualTo(1));
            Assert.That(blend[0].Snapshot, Is.SameAs(latest));
            Assert.That(blend[0].Weight, Is.EqualTo(1f));
        });

        var beforeRenderOff = sunlight.GetStationSunlight();
        await server.WaitPost(() => server.CfgMan.SetCVar(ContentCCVars.StationSunlightRender, false));
        await pair.RunTicksSync(24);
        await pair.Client.WaitAssertion(() =>
        {
            Assert.That(overlays.HasOverlay<StationSunlightOverlay>(), Is.False);
            var latest = sunlight.GetStationSunlight()!;
            Assert.That(latest, Is.Not.SameAs(beforeRenderOff));
            Assert.That(latest.Regions, Is.Not.Empty);
        });

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(ContentCCVars.StationSunlight, false);
            server.CfgMan.SetCVar(ContentCCVars.StationSunlightRender, true);
        });
        await pair.RunTicksSync(24);
        await pair.Client.WaitAssertion(() =>
        {
            Assert.That(overlays.HasOverlay<StationSunlightOverlay>(), Is.True);
            Assert.That(sunlight.GetStationSunlight()!.Regions, Is.Empty);
        });

        await pair.CleanReturnAsync();

        Task CheckLight(bool expected)
        {
            return pair.Client.WaitAssertion(() =>
            {
                var snapshot = sunlight.GetStationSunlight()!;
                var region = snapshot.Regions.Single(region => region.Map == netMap);
                Assert.That(IsLit(snapshot, region, new Vector2(0.5f, 0.5f)), Is.EqualTo(expected));
            });
        }
    }

    [TestCase(2, -1, 2, 0.75f)]
    [TestCase(4, -1, 4, 0.25f)]
    [TestCase(4, 50, 4, 1f / 6f)]
    [TestCase(4, 0, 3, 1f / 3f)]
    public void TemporalWindowUsesConfiguredFrameCountAndFade(int frames, int fadeMs, int count, float leadingWeight)
    {
        var samples = new PlanetLightSystem.SunlightSample[4];
        for (var i = 0; i < samples.Length; i++)
            samples[i] = new PlanetLightSystem.SunlightSample(new StationSunlightEvent(Vector2.UnitX, []),
                TimeSpan.FromMilliseconds(i * 100));

        var result = new PlanetLightSystem.SunlightBlendSample[PlanetLightSystem.MaxBlendSamples];
        var used = PlanetLightSystem.BlendSunlightSamples(samples, TimeSpan.FromMilliseconds(275), frames, fadeMs, result);
        Assert.That(used, Is.EqualTo(count));
        Assert.That(result[0].Snapshot, Is.SameAs(samples[fadeMs == 0 ? 2 : 3].Snapshot));
        Assert.That(result[0].Weight, Is.EqualTo(leadingWeight).Within(0.0001f));
        Assert.That(result.Take(used).Sum(sample => sample.Weight), Is.EqualTo(1f).Within(0.0001f));
    }

    [Test]
    public async Task ConsolePanelsAndRaysAgreeOnCardinalDirections()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var solar = server.System<PowerSolarSystem>();
        var transform = server.System<SharedTransformSystem>();
        var ui = server.System<SharedUserInterfaceSystem>();
        var sunlight = pair.Client.System<PlanetLightSystem>();
        EntityUid panel = default;
        EntityUid console = default;

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(ContentCCVars.SunAngularSpeed, 0f);
            server.System<StationSystem>().InitializeNewStation(new StationConfig
            {
                StationPrototype = "TestStation",
                StationComponentOverrides = new(),
            }, [map.Grid.Owner]);
            var position = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            panel = server.EntMan.SpawnAttachedTo("SolarPanel", position);
            console = server.EntMan.SpawnAttachedTo("ComputerSolarControl", position);
            var viewer = server.EntMan.SpawnAttachedTo(null, position);
            server.EntMan.AddComponent<EyeComponent>(viewer);
            server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), viewer);
        });

        var testAngles = new[]
        {
            (0, new Vector2(0, -1)), (90, Vector2.UnitX),
            (180, Vector2.UnitY), (270, -Vector2.UnitX),
        };
        foreach (var (degrees, towardsSun) in testAngles)
        {
            var angle = Angle.FromDegrees(degrees);
            await server.WaitPost(() =>
            {
                solar.TowardsSun = angle;
                solar.TargetPanelRotation = angle;
            });
            await pair.RunTicksSync(75);
            await server.WaitAssertion(() =>
            {
                Assert.That(ui.TryGetUiState<SolarControlConsoleBoundInterfaceState>(console,
                    SolarControlConsoleUiKey.Key, out var state), Is.True);
                Assert.That(state!.TowardsSun.Degrees, Is.EqualTo(degrees).Within(0.001));
                CheckVector(transform.GetWorldRotation(panel).ToWorldVec(), towardsSun);
                Assert.That(server.EntMan.GetComponent<SolarPanelComponent>(panel).Coverage, Is.EqualTo(1f).Within(0.001f));
                CheckVector(SolarControlNotARadar.ToCompassVector(state.TowardsSun), towardsSun * new Vector2(1, -1));
            });
            await pair.Client.WaitAssertion(() => CheckVector(sunlight.GetStationSunlight()!.Direction, -towardsSun));
        }

        var beforeWrap = new SolarControlConsoleBoundInterfaceState(0, 0, 0,
            Angle.FromDegrees(359), Angle.FromDegrees(2), TimeSpan.Zero);
        var afterWrap = beforeWrap.SunAngleAt(TimeSpan.FromSeconds(1));
        Assert.That(afterWrap.Degrees, Is.EqualTo(1).Within(0.001));
        Assert.That(Vector2.Dot(beforeWrap.TowardsSun.ToWorldVec(), afterWrap.ToWorldVec()), Is.GreaterThan(0.999f));

        await server.WaitPost(() =>
        {
            solar.TowardsSun = Angle.FromDegrees(359.5);
            server.CfgMan.SetCVar(ContentCCVars.SunAngularSpeed, 2f);
        });
        await pair.RunTicksSync(45);
        await server.WaitAssertion(() => Assert.That(solar.TowardsSun.Degrees, Is.InRange(0d, 5d)));
        await pair.Client.WaitAssertion(() =>
        {
            Assert.That(Vector2.Dot(sunlight.GetStationSunlight()!.Direction, Vector2.UnitY), Is.GreaterThan(0.999f));
        });

        await pair.CleanReturnAsync();
    }

    private static void CheckVector(Vector2 actual, Vector2 expected)
    {
        Assert.That(Vector2.Distance(actual, expected), Is.LessThan(0.001f));
    }

    private static bool IsLit(StationSunlightEvent snapshot, SunlightRegion region, Vector2 point)
    {
        var direction = snapshot.Direction;
        var across = new Vector2(-direction.Y, direction.X);
        var offset = Vector2.Dot(point, across);
        var depth = Vector2.Dot(point, direction);
        foreach (var strip in region.Trapezoids)
        {
            if (offset < strip.MinOffset || offset >= strip.MaxOffset)
                continue;

            var fraction = (offset - strip.MinOffset) / (strip.MaxOffset - strip.MinOffset);
            var near = strip.StartAtMin + (strip.StartAtMax - strip.StartAtMin) * fraction;
            var far = strip.EndAtMin + (strip.EndAtMax - strip.EndAtMin) * fraction;
            if (depth >= near && depth < far)
                return true;
        }

        return false;
    }
}
