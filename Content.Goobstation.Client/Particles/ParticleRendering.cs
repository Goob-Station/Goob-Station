using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Goobstation.Client.Particles;

public static class ParticleRendering
{
    private static readonly Vector2 Uv2BottomLeft = new(0f, 0f);
    private static readonly Vector2 Uv2BottomRight = new(1f, 0f);
    private static readonly Vector2 Uv2TopRight = new(1f, 1f);
    private static readonly Vector2 Uv2TopLeft = new(0f, 1f);

    public static ushort[] BuildQuadIndices(int quadCount)
    {
        var indices = new ushort[quadCount * 6];
        for (var quad = 0; quad < quadCount; quad++)
        {
            var vertex = quad * 4;
            var index = quad * 6;
            indices[index] = (ushort) vertex;
            indices[index + 1] = (ushort) (vertex + 1);
            indices[index + 2] = (ushort) (vertex + 2);
            indices[index + 3] = (ushort) vertex;
            indices[index + 4] = (ushort) (vertex + 2);
            indices[index + 5] = (ushort) (vertex + 3);
        }

        return indices;
    }

    public static (Texture Source, Box2 UV) ResolveAtlas(Texture texture)
    {
        if (texture is not AtlasTexture atlas)
            return (texture, new Box2(0f, 0f, 1f, 1f));

        var width = (float) atlas.SourceTexture.Width;
        var height = (float) atlas.SourceTexture.Height;
        var region = atlas.SubRegion;
        return (atlas.SourceTexture,
            new Box2(region.Left / width, (height - region.Bottom) / height, region.Right / width, (height - region.Top) / height));
    }

    public static Texture GetFrame(ActiveEmitter emitter, ParticleData particle)
    {
        return emitter.Proto.RandomFrame
            ? emitter.Frames[particle.Frame % emitter.Frames.Length]
            : emitter.Frames[emitter.AnimFrame];
    }

    public static bool OnFloor(ActiveEmitter emitter, ParticleData particle)
    {
        return emitter.Proto.SettleOnFloor && (particle.Grounded || emitter.Proto.HeightGravity <= 0f);
    }

    public static Color GetColor(ActiveEmitter emitter, ParticleData particle)
    {
        var proto = emitter.Proto;
        var overrides = emitter.Overrides;
        var progress = particle.AgeRatio;
        var color = proto.ColorOverLifetime.Count > 0
            ? ParticleSystem.SampleColorCurve(proto.ColorOverLifetime, progress)
            : Color.InterpolateBetween(overrides?.StartColor ?? proto.StartColor, overrides?.EndColor ?? proto.EndColor, progress);

        if ((overrides?.ColorOverride ?? emitter.ColorOverride) is { } tint)
            color = new Color(color.R * tint.R, color.G * tint.G, color.B * tint.B, color.A * tint.A);

        return proto.AlphaOverLifetime.Count > 0
            ? color.WithAlpha(color.A * ParticleSystem.SampleCurve(proto.AlphaOverLifetime, progress))
            : color;
    }

    public static float GetHalfSize(ActiveEmitter emitter, ParticleData particle)
    {
        var proto = emitter.Proto;
        var halfSize = (emitter.Overrides?.ParticleSize ?? proto.ParticleSize) * 0.5f * particle.SpawnIntensity * particle.SizeMultiplier;
        return proto.SizeOverLifetime.Count > 0
            ? halfSize * ParticleSystem.SampleCurve(proto.SizeOverLifetime, particle.AgeRatio)
            : halfSize;
    }

    public static void WriteQuad(
        Span<DrawVertexUV2DColor> vertices,
        int quad,
        Vector2 center,
        Vector2 halfSize,
        float cos,
        float sin,
        Box2 uv,
        Color color)
    {
        var right = new Vector2(cos, sin) * halfSize.X;
        var up = new Vector2(-sin, cos) * halfSize.Y;
        var vertex = quad * 4;
        vertices[vertex] = new DrawVertexUV2DColor(center - right - up, uv.BottomLeft, color) { UV2 = Uv2BottomLeft };
        vertices[vertex + 1] = new DrawVertexUV2DColor(center + right - up, uv.BottomRight, color) { UV2 = Uv2BottomRight };
        vertices[vertex + 2] = new DrawVertexUV2DColor(center + right + up, uv.TopRight, color) { UV2 = Uv2TopRight };
        vertices[vertex + 3] = new DrawVertexUV2DColor(center - right + up, uv.TopLeft, color) { UV2 = Uv2TopLeft };
    }
}
