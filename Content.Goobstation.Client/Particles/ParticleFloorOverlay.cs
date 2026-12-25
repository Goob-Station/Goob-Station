using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Goobstation.Client.Particles;

public sealed partial class ParticleFloorOverlay : Overlay
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private const int MaxQuads = 4096;
    private const float CullMargin = 3f;
    private const float MinShadowHeight = 0.02f;
    private const float ShadowFalloff = 0.6f;
    private const float MinShadowFade = 0.25f;

    private readonly ParticleSystem _system;
    private readonly DrawVertexUV2DColor[] _vertices = new DrawVertexUV2DColor[MaxQuads * 4];
    private readonly ushort[] _indices = ParticleRendering.BuildQuadIndices(MaxQuads);

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    public ParticleFloorOverlay(ParticleSystem system)
    {
        IoCManager.InjectDependencies(this);
        _system = system;
        ZIndex = (int) DrawDepth.FloorEffects;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var eyeAngle = (float) _eye.CurrentEye.Rotation;
        var bounds = args.WorldBounds.Enlarged(CullMargin);
        var emitters = _system.GetEmitters();

        for (var pass = 0; pass < 2; pass++)
        {
            var shadows = pass == 0;
            foreach (var emitter in emitters)
            {
                if (emitter.MapCoords.MapId != args.MapId
                    || emitter.Frames.Length == 0
                    || (shadows ? emitter.Proto.GroundShadow <= 0f : !emitter.Proto.SettleOnFloor)
                    || !bounds.Contains(emitter.MapCoords.Position))
                    continue;

                DrawEmitter(handle, emitter, eyeAngle, shadows);
            }
        }

        handle.UseShader(null);
    }

    private void DrawEmitter(DrawingHandleWorld handle, ActiveEmitter emitter, float eyeAngle, bool shadows)
    {
        var count = 0;
        Texture? atlas = null;
        foreach (var particle in emitter.Particles)
        {
            if (count >= MaxQuads)
                break;

            if (!particle.Alive
                || (shadows ? particle.Height < MinShadowHeight : !ParticleRendering.OnFloor(emitter, particle)))
                continue;

            var (source, uv) = ParticleRendering.ResolveAtlas(ParticleRendering.GetFrame(emitter, particle));
            atlas = source;

            var color = ParticleRendering.GetColor(emitter, particle);
            if (shadows)
            {
                var fade = Math.Clamp(1f - particle.Height * ShadowFalloff, MinShadowFade, 1f);
                color = Color.Black.WithAlpha(color.A * emitter.Proto.GroundShadow * fade);
            }

            var halfSize = ParticleRendering.GetHalfSize(emitter, particle);
            var rotation = particle.Rotation - eyeAngle;
            var origin = emitter.Proto.WorldSpace ? particle.SpawnOrigin : emitter.MapCoords.Position;
            ParticleRendering.WriteQuad(_vertices,
                count,
                origin + new Angle(-eyeAngle).RotateVec(particle.LocalOffset),
                new Vector2(halfSize, halfSize),
                MathF.Cos(rotation),
                MathF.Sin(rotation),
                uv,
                color);
            count++;
        }

        if (count == 0 || atlas == null)
            return;

        handle.UseShader(shadows ? null : GetShader(emitter));
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList,
            atlas,
            _indices.AsSpan(0, count * 6),
            _vertices.AsSpan(0, count * 4));
    }

    private ShaderInstance? GetShader(ActiveEmitter emitter)
    {
        var id = emitter.Overrides?.Shader ?? emitter.Proto.Shader;
        return !string.IsNullOrEmpty(id) && _proto.Resolve<ShaderPrototype>(id, out var shader)
            ? shader.Instance()
            : null;
    }
}
