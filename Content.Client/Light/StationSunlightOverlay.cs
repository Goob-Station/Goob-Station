// SPDX-License-Identifier: AGPL-3.0-or-later

using System.IO;
using System.Numerics;
using Content.Client.Graphics;
using Content.Client.Light.EntitySystems;
using Content.Shared.Light;
using Robust.Client.Graphics;
using Robust.Shared.ContentPack;
using Robust.Shared.Enums;
using Robust.Shared.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Profiling;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Color = Robust.Shared.Maths.Color;

namespace Content.Client.Light;

internal sealed class StationSunlightOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> Unshaded = "unshaded";
    private static readonly ProtoId<ShaderPrototype> Composite = "StationSunlightComposite";
    private static readonly ProtoId<ShaderPrototype> Transmission = "StationSunlightTransmission";
    // Filter glass in a linear, high-precision target so multiple thin panes do not quantize to opaque edges.
    private static readonly RenderTargetFormatParameters MaskFormat = new(RenderTargetColorFormat.Rgba16F);
    private static readonly TextureSampleParameters MaskSampling = new() { Filter = true };
    private static readonly string[] HistoryUniforms = ["HistoryMask1", "HistoryMask2", "HistoryMask3"];

    [Dependency] private readonly ProfManager _prof = default!;
    [Dependency] private readonly IClyde _clyde = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;

    private readonly PlanetLightSystem _lighting;
    private readonly IEntityManager _entities;
    private readonly SharedTransformSystem _transform;
    private readonly OverlayResourceCache<SunlightTargets> _resources = new();
    private readonly PlanetLightSystem.SunlightBlendSample[] _samples = new PlanetLightSystem.SunlightBlendSample[PlanetLightSystem.MaxBlendSamples];
    private readonly SunlightGlassStrip[] _glassStrips = new SunlightGlassStrip[SunlightProjectionGeometry.MaxGlassStrips];
    private readonly Vector2[] _glassContour = new Vector2[SunlightProjectionGeometry.MaxVertices];
    private readonly Vector2[] _projectionVertices = new Vector2[SunlightProjectionGeometry.MaxVertices];
    private readonly DrawVertexUV2DColor[] _projectionPolygon = new DrawVertexUV2DColor[SunlightProjectionGeometry.MaxVertices];
    private ShaderInstance? _composite;
    private (string Name, IWritableDirProvider Data)? _labCapture;

    public override OverlaySpace Space => OverlaySpace.BeforeLighting;

    public StationSunlightOverlay(PlanetLightSystem lighting, IEntityManager entities)
    {
        IoCManager.InjectDependencies(this);
        _lighting = lighting;
        _entities = entities;
        _transform = entities.System<SharedTransformSystem>();
        ZIndex = AfterLightTargetOverlay.ContentZIndex + 2;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        using var profile = _prof.IsEnabled ? _prof.Group(StationSunlightLabProfile.DrawGroup) : (ProfManager.GroupGuard?) null;
        var viewport = args.Viewport;
        if (viewport.Eye is not { } eye || _lighting.GetStationSunlight() is not { Regions.Length: > 0 } latest)
            return;

        var map = _entities.GetNetEntity(args.MapUid);
        var count = _lighting.GetSunlightBlend(latest, _samples);
        var current = _samples[0].Snapshot;
        var currentProjections = current.GetProjections(map);
        var latestProjections = latest.GetProjections(map);
        var worldBounds = args.WorldBounds;
        var center = args.WorldAABB.Center;
        // A teleported eye or a newly subscribed camera should show its newest data immediately.
        if (current != latest && (!SameProjectionPartition(currentProjections, latestProjections)
            || !Covers(current, map, center) && Covers(latest, map, center)))
        {
            current = latest;
            currentProjections = latestProjections;
            _samples[0] = new PlanetLightSystem.SunlightBlendSample(latest, 1f);
            count = 1;
        }

        var lightTarget = viewport.LightRenderTarget;
        var resources = _resources.GetForViewport(viewport, static _ => new SunlightTargets());
        var resolutionScale = _lighting.SunlightRenderScale;
        var size = new Vector2i(
            Math.Max(1, (int) MathF.Round(lightTarget.Size.X * resolutionScale)),
            Math.Max(1, (int) MathF.Round(lightTarget.Size.Y * resolutionScale)));
        var maskScale = viewport.RenderScale * (size / (Vector2) viewport.Size);
        var direction = _lighting.GetSunlightProjectionDirection(latest);

        // Every mask uses the current camera transform, even when its geometry came from an older snapshot.
        var samples = _samples.AsSpan(0, count);
        var handle = args.WorldHandle;
        var currentMask = RenderMask(resources.GetMask(current, samples), args, map, current,
            currentProjections?.WorldPolygons, size, maskScale);
        if (currentMask == null)
            return;

        var blend = _composite ??= _prototypes.Index(Composite).InstanceUnique();
        var historyWeights = Vector3.Zero;
        for (var i = 0; i < HistoryUniforms.Length; i++)
        {
            IRenderTexture? history = null;
            if (i + 1 < count && samples[i + 1].Weight > 0f)
            {
                var sample = samples[i + 1];
                var projections = sample.Snapshot.GetProjections(map);
                if (SameProjectionPartition(currentProjections, projections))
                    history = RenderMask(resources.GetMask(sample.Snapshot, samples), args, map,
                        sample.Snapshot, projections?.WorldPolygons, size, maskScale);
                if (history != null)
                    historyWeights[i] = sample.Weight;
            }

            blend.SetParameter(HistoryUniforms[i], (history ?? currentMask).Texture);
        }

        // Moving occluders use the latest contours and the current frame's grid poses. A single
        // mask applies them after history blending, so rotation leaves no old copies of their shadows.
        var live = RenderLiveMask(resources.Live, args, latestProjections?.Groups, direction, size, maskScale);
        if (_labCapture is { } capture)
        {
            _labCapture = null;
            CaptureMask(currentMask, capture, "base");
            if (live != null)
                CaptureMask(live, capture, "live");
        }
        blend.SetParameter("LiveMask", live?.Texture ?? Texture.White);
        blend.SetParameter("ApplyLiveMask", live != null);
        blend.SetParameter("HistoryWeights", historyWeights);
        blend.SetParameter("BlurRadius", _lighting.SunlightBlurRadius);
        var lightScale = viewport.RenderScale * (lightTarget.Size / (Vector2) viewport.Size);
        var worldToLight = lightTarget.GetWorldToLocalMatrix(eye, lightScale);
        handle.RenderInRenderTarget(lightTarget, () =>
        {
            handle.SetTransform(worldToLight);
            handle.UseShader(blend);
            handle.DrawTextureRect(currentMask.Texture, worldBounds, _lighting.SunlightColor);
        }, null);
    }

    internal void CaptureLabMask(string name, IWritableDirProvider data)
    {
        _labCapture = (name, data);
    }

    private static void CaptureMask(IRenderTexture texture, (string Name, IWritableDirProvider Data) capture, string suffix)
    {
        texture.CopyPixelsToMemory<Rgb24>(image =>
        {
            using var file = capture.Data.Open(StationSunlightLabSystem.Output / $"{capture.Name}-mask-{suffix}.png",
                FileMode.Create, FileAccess.Write, FileShare.None);
            image.SaveAsPng(file);
            image.Dispose();
        });
    }

    internal static bool SameProjectionPartition(SunlightProjectionSet? first, SunlightProjectionSet? second)
    {
        if ((first?.LivePartition ?? 0) != (second?.LivePartition ?? 0))
            return false;

        ReadOnlySpan<NetEntity> firstGrids = first?.MovingGrids;
        ReadOnlySpan<NetEntity> secondGrids = second?.MovingGrids;
        return firstGrids.SequenceEqual(secondGrids);
    }

    private static bool Covers(StationSunlightEvent snapshot, NetEntity map, Vector2 point)
    {
        foreach (var region in snapshot.Regions)
        {
            if (region.Map == map && region.Bounds.Contains(point))
                return true;
        }

        return false;
    }

    private IRenderTexture? RenderMask(SunlightMask mask, in OverlayDrawArgs args, NetEntity map,
        StationSunlightEvent snapshot, SunlightProjectionPolygon[]? frozen, Vector2i size, Vector2 scale)
    {
        if (mask.Snapshot != snapshot || mask.Map != map)
        {
            mask.Snapshot = snapshot;
            mask.Map = map;
            mask.Bounds.Clear();
            mask.Vertices.Clear();
            mask.WorldToMask = null;
            foreach (var region in snapshot.Regions)
            {
                if (region.Map != map)
                    continue;

                mask.Bounds.Add(region.Bounds);
                foreach (var trapezoid in region.Trapezoids)
                    AppendTrapezoid(mask.Vertices, trapezoid);
            }
        }

        if (mask.Bounds.Count == 0)
            return null;

        var target = EnsureTarget(ref mask.Target, ref mask.WorldToMask, size);
        var worldToMask = target.GetWorldToLocalMatrix(args.Viewport.Eye!, scale);
        if (mask.WorldToMask == worldToMask)
            return target;

        mask.WorldToMask = worldToMask;
        var direction = snapshot.Direction;
        var sunToWorld = new Matrix3x2(direction.X, direction.Y, -direction.Y, direction.X, 0f, 0f);
        var shader = _prototypes.Index(Unshaded).Instance();
        var handle = args.WorldHandle;

        handle.RenderInRenderTarget(target, () =>
        {
            handle.UseShader(shader);
            handle.SetTransform(worldToMask);
            // An opaque black pixel is a known shadow. Transparent pixels have no data to blend.
            foreach (var bounds in mask.Bounds)
                handle.DrawRect(bounds, Color.Black);

            if (mask.Vertices.Count > 0)
            {
                handle.SetTransform(sunToWorld * worldToMask);
                handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, mask.Vertices, Color.White);
            }

            if (frozen is not { Length: > 0 })
                return;

            handle.SetTransform(worldToMask);
            handle.UseShader(_prototypes.Index(Transmission).Instance());
            var raster = new ProjectionRaster(worldToMask);
            foreach (var polygon in frozen)
                DrawProjection(handle, polygon.Points, polygon.Transmission, direction, polygon.GlassBeam, raster);
        }, Color.Transparent);

        return target;
    }

    // Invalidate cached transforms after reallocating targets so a resized viewport cannot sample an empty mask.
    private IRenderTexture EnsureTarget(ref IRenderTexture? target, ref Matrix3x2? transform, Vector2i size)
    {
        if (target != null && target.Size == size)
            return target;

        target?.Dispose();
        transform = null;
        return target = _clyde.CreateRenderTarget(size, MaskFormat, MaskSampling, "station-sunlight-mask");
    }

    private IRenderTexture? RenderLiveMask(SunlightLiveMask mask, in OverlayDrawArgs args, SunlightProjectionGroup[]? groups,
        Vector2 direction, Vector2i size, Vector2 scale)
    {
        if (groups is not { Length: > 0 })
            return null;

        var dirty = mask.Groups != groups || mask.Direction != direction;
        mask.Groups = groups;
        mask.Direction = direction;
        if (mask.Poses.Length != groups.Length)
            mask.Poses = new Matrix3x2?[groups.Length];

        for (var i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            Matrix3x2? pose = Matrix3x2.CreateRotation((float) group.Rotation.Theta)
                * Matrix3x2.CreateTranslation(group.Position);
            // The transform system has already interpolated the pose for the current frame.
            if (_lighting.PredictSunlight && _entities.TryGetEntity(group.Grid, out var grid)
                && _entities.TryGetComponent(grid.Value, out TransformComponent? transform) && transform.MapUid is { } gridMap)
                pose = gridMap == args.MapUid ? _transform.GetWorldMatrix(transform) : null;

            dirty |= mask.Poses[i] != pose;
            mask.Poses[i] = pose;
        }

        var target = EnsureTarget(ref mask.Target, ref mask.WorldToMask, size);
        var worldToMask = target.GetWorldToLocalMatrix(args.Viewport.Eye!, scale);
        if (mask.WorldToMask == worldToMask && !dirty)
            return target;

        mask.WorldToMask = worldToMask;
        var handle = args.WorldHandle;
        var farDepth = SunlightProjectionGeometry.FarDepth(args.WorldAABB, direction);
        handle.RenderInRenderTarget(target, () =>
        {
            handle.SetTransform(worldToMask);
            handle.UseShader(_prototypes.Index(Transmission).Instance());
            var raster = new ProjectionRaster(worldToMask);
            for (var i = 0; i < groups.Length; i++)
            {
                if (mask.Poses[i] is not { } pose)
                    continue;

                foreach (var polygon in groups[i].Polygons)
                {
                    if (polygon.Transmission == Color.Black)
                    {
                        var count = SunlightProjectionGeometry.Project(polygon.Points, pose, direction, farDepth, _projectionVertices);
                        DrawProjection(handle, _projectionVertices.AsSpan(0, count), polygon.Transmission, direction, null, raster);
                        continue;
                    }

                    var stripCount = SunlightProjectionGeometry.GetGlassStrips(polygon.Points, pose, direction,
                        farDepth, _glassStrips, _glassContour);
                    foreach (var strip in _glassStrips.AsSpan(0, stripCount))
                    {
                        SunlightProjectionGeometry.ProjectGlassStrip(strip, direction, farDepth, _projectionVertices);
                        DrawProjection(handle, _projectionVertices.AsSpan(0, 4), polygon.Transmission, direction, strip.Beam, raster);
                    }
                }
            }
        }, Color.White);
        return target;
    }

    // Fall back to a flat mask for opaque geometry and only evaluate optical thickness for glass.
    private void DrawProjection(DrawingHandleWorld handle, ReadOnlySpan<Vector2> points, Color transmission,
        Vector2 direction, SunlightGlassBeam? glass, in ProjectionRaster raster)
    {
        if (points.Length < 3)
            return;

        // UV and UV2 carry the geometry of one linear chord band. The constant alpha
        // carries two 11-bit chord lengths, leaving all three tint channels available.
        var polygon = _projectionPolygon.AsSpan(0, points.Length);
        var across = new Vector2(-direction.Y, direction.X);
        var uv2 = Vector2.Zero;
        if (glass is { } band)
        {
            uv2 = new Vector2(band.EndOffset - band.ExitOffset, band.ExitSlope);
            transmission = transmission.WithAlpha(PackChordLengths(band.StartChord, band.EndChord));
        }

        for (var i = 0; i < points.Length; i++)
        {
            var point = points[i];
            var source = point;
            var uv = Vector2.Zero;
            if (glass is { } beam)
            {
                source = raster.SnapToPixel(point);
                uv = new Vector2(Vector2.Dot(source, across) - beam.ExitOffset,
                    Vector2.Dot(source, direction) - beam.ExitDepth);
            }
            polygon[i] = new DrawVertexUV2DColor(source, uv, transmission) { UV2 = uv2 };
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, Texture.White, polygon);
    }

    private readonly struct ProjectionRaster
    {
        private readonly Matrix3x2 _worldToMask;
        private readonly Matrix3x2 _maskToWorld;

        public ProjectionRaster(Matrix3x2 worldToMask)
        {
            _worldToMask = worldToMask;
            Matrix3x2.Invert(worldToMask, out _maskToWorld);
        }

        public Vector2 SnapToPixel(Vector2 point)
        {
            // Clyde snaps vertices to target pixels. Sample the coordinates at the same position
            // so two overlapping bands evaluate the same world point, even at low mask resolution.
            var pixel = Vector2.Transform(point, _worldToMask);
            pixel = new Vector2(MathF.Floor(pixel.X + 0.5f), MathF.Floor(pixel.Y + 0.5f));
            return Vector2.Transform(pixel, _maskToWorld);
        }
    }

    private static float PackChordLengths(float start, float end)
    {
        const int codeCount = 2048;
        const float maxChord = 8f;
        var low = MathF.Round(Math.Clamp(start / maxChord, 0f, 1f) * (codeCount - 1));
        var high = MathF.Round(Math.Clamp(end / maxChord, 0f, 1f) * (codeCount - 1));
        return (high * codeCount + low) / (codeCount * codeCount);
    }

    private static void AppendTrapezoid(List<Vector2> vertices, SunlightTrapezoid strip)
    {
        var a = new Vector2(strip.StartAtMin, strip.MinOffset);
        var b = new Vector2(strip.EndAtMin, strip.MinOffset);
        var c = new Vector2(strip.EndAtMax, strip.MaxOffset);
        var d = new Vector2(strip.StartAtMax, strip.MaxOffset);
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(a);
        vertices.Add(c);
        vertices.Add(d);
    }

    // Dispose viewport history when a render mode or session changes.
    internal void ClearMasks() => _resources.Dispose();

    protected override void DisposeBehavior()
    {
        ClearMasks();
        _composite?.Dispose();
        base.DisposeBehavior();
    }

    private sealed class SunlightTargets : IDisposable
    {
        private readonly SunlightMask[] _masks = [new(), new(), new(), new()];
        public readonly SunlightLiveMask Live = new();

        public SunlightMask GetMask(StationSunlightEvent snapshot, ReadOnlySpan<PlanetLightSystem.SunlightBlendSample> samples)
        {
            foreach (var mask in _masks)
            {
                if (mask.Snapshot == snapshot)
                    return mask;
            }

            foreach (var mask in _masks)
            {
                var inUse = false;
                foreach (var sample in samples)
                {
                    if (sample.Snapshot != mask.Snapshot)
                        continue;

                    inUse = true;
                    break;
                }

                if (!inUse)
                    return mask;
            }

            throw new InvalidOperationException("The sunlight blend contains more distinct snapshots than mask slots.");
        }

        public void Dispose()
        {
            foreach (var mask in _masks)
                mask.Target?.Dispose();
            Live.Target?.Dispose();
        }
    }

    private sealed class SunlightMask
    {
        public readonly List<Box2> Bounds = [];
        public readonly List<Vector2> Vertices = [];
        public IRenderTexture? Target;
        public StationSunlightEvent? Snapshot;
        public NetEntity Map;
        public Matrix3x2? WorldToMask;
    }

    private sealed class SunlightLiveMask
    {
        public IRenderTexture? Target;
        public Matrix3x2? WorldToMask;
        public Matrix3x2?[] Poses = [];
        public SunlightProjectionGroup[]? Groups;
        public Vector2 Direction;
    }
}
