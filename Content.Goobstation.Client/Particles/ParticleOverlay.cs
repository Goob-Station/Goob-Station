// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Particles;

/// <summary>
/// Draws all live particles for every active emitter each frame.
/// </summary>
public sealed partial class ParticleOverlay : Overlay
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly ParticleSystem _system;
    private readonly Dictionary<string, ShaderInstance?> _shaderCache = new();
    private readonly List<ActiveEmitter> _sortBuffer = new();
    private static readonly Comparison<ActiveEmitter> RenderLayerComparison =
        (a, b) => (a.Overrides?.RenderLayer ?? a.Proto.RenderLayer)
            .CompareTo(b.Overrides?.RenderLayer ?? b.Proto.RenderLayer);

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    // Engine cap on quads per <c>DrawPrimitives</c> call, we never want to feed more than this in a single submit.
    private const int MaxQuadsPerDraw = 16383;

    private const float CullMargin = 3f;

    private readonly DrawVertexUV2DColor[] _vertexScratch = new DrawVertexUV2DColor[MaxQuadsPerDraw * 4];
    private readonly ushort[] _indexScratch;

    public ParticleOverlay(ParticleSystem system)
    {
        IoCManager.InjectDependencies(this);
        _system = system;
        _indexScratch = ParticleRendering.BuildQuadIndices(MaxQuadsPerDraw);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var mapId = args.MapId;
        var eyeAngle = (float)_eye.CurrentEye.Rotation;
        var cosR = MathF.Cos(-eyeAngle);
        var sinR = MathF.Sin(-eyeAngle);

        _sortBuffer.Clear();
        var live = _system.GetEmitters();
        for (var i = 0; i < live.Count; i++)
            _sortBuffer.Add(live[i]);
        _sortBuffer.Sort(RenderLayerComparison);

        string? activeShader = null;
        var cullBounds = args.WorldBounds.Enlarged(CullMargin);

        foreach (var emitter in _sortBuffer)
        {
            if (emitter.MapCoords.MapId != mapId) continue;
            if (!cullBounds.Contains(emitter.MapCoords.Position)) continue;
            if (emitter.Frames.Length == 0) continue;

            var proto = emitter.Proto;
            var ovr = emitter.Overrides;
            var randomFrame = proto.RandomFrame && emitter.Frames.Length > 1;
            var (drawTex, uv) = ParticleRendering.ResolveAtlas(emitter.Frames[emitter.AnimFrame]);

            var wantedShader = ovr?.Shader ?? (string.IsNullOrEmpty(proto.Shader) ? null : proto.Shader);
            if (wantedShader != activeShader)
            {
                if (wantedShader != null)
                {
                    if (!_shaderCache.TryGetValue(wantedShader, out var cached))
                    {
                        if (_proto.Resolve<ShaderPrototype>(wantedShader, out var shaderProto))
                            cached = shaderProto.Instance();
                        _shaderCache[wantedShader] = cached;
                    }
                    handle.UseShader(cached);
                }
                else
                {
                    handle.UseShader(null);
                }
                activeShader = wantedShader;
            }

            var screenOrigin = emitter.MapCoords.Position;
            var stretchFactor = ovr?.StretchFactor ?? proto.StretchFactor;

            var verts = _vertexScratch.AsSpan();
            var quadCount = 0;

            foreach (var particle in emitter.Particles)
            {
                if (!particle.Alive || ParticleRendering.OnFloor(emitter, particle)) continue;

                if (quadCount >= MaxQuadsPerDraw)
                {
                    handle.DrawPrimitives(
                        DrawPrimitiveTopology.TriangleList,
                        drawTex,
                        _indexScratch.AsSpan(0, quadCount * 6),
                        verts.Slice(0, quadCount * 4));
                    quadCount = 0;
                }

                if (randomFrame)
                    uv = ParticleRendering.ResolveAtlas(ParticleRendering.GetFrame(emitter, particle)).UV;

                var color = ParticleRendering.GetColor(emitter, particle);
                var halfSize = ParticleRendering.GetHalfSize(emitter, particle);

                var local = particle.LocalOffset;
                local.Y += particle.Height;
                var worldOffset = new Vector2(local.X * cosR - local.Y * sinR,
                                              local.X * sinR + local.Y * cosR);
                var origin = proto.WorldSpace ? particle.SpawnOrigin : screenOrigin;
                var worldPos = origin + worldOffset;

                float halfX = halfSize;
                float halfY = halfSize;
                float cos, sin;
                var velocity = particle.Velocity;
                velocity.Y += particle.HeightVelocity;
                var velSq = velocity.LengthSquared();
                if (stretchFactor > 0f && velSq > 0.000001f)
                {
                    var velLen = MathF.Sqrt(velSq);
                    halfY = halfSize * (1f + velLen * stretchFactor);
                    var invLen = 1f / velLen;
                    var cosVel = velocity.Y * invLen;
                    var sinVel = -velocity.X * invLen;
                    cos = cosR * cosVel - sinR * sinVel;
                    sin = sinR * cosVel + cosR * sinVel;
                }
                else
                {
                    var totalRot = -eyeAngle + particle.Rotation;
                    cos = MathF.Cos(totalRot);
                    sin = MathF.Sin(totalRot);
                }

                ParticleRendering.WriteQuad(verts, quadCount, worldPos, new Vector2(halfX, halfY), cos, sin, uv, color);
                quadCount++;
            }

            if (quadCount == 0)
                continue;

            handle.DrawPrimitives(
                DrawPrimitiveTopology.TriangleList,
                drawTex,
                _indexScratch.AsSpan(0, quadCount * 6),
                verts.Slice(0, quadCount * 4));
        }

        _sortBuffer.Clear();
        handle.UseShader(null);
    }
}
