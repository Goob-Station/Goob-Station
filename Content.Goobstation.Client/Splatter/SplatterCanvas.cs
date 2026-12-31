using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Splatter;

public readonly record struct SplatterSurface(float Moisture, float Drag, float Opacity);

public sealed class SplatterCanvas : IDisposable
{
    private const int MaxQuads = 16383;
    private const int InitialQuads = 256;

    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded";
    private static readonly ProtoId<ShaderPrototype> CutShader = "SplatterCut";
    private static readonly ProtoId<ShaderPrototype> ShadeShader = "SplatterShade";

    private static readonly Color Empty = new(0f, 0f, 0f, 0f);
    private static readonly ushort[] Indices = BuildIndices();

    private readonly IClyde _clyde;
    private readonly ShaderInstance _unshaded;
    private readonly ShaderInstance _cut;
    private readonly ShaderInstance _shade;
    private readonly DrawVertexUV2DColor[] _page = new DrawVertexUV2DColor[4];

    private DrawVertexUV2DColor[] _field = new DrawVertexUV2DColor[InitialQuads * 4];
    private DrawVertexUV2DColor[] _surface = new DrawVertexUV2DColor[InitialQuads * 4];
    private DrawVertexUV2DColor[] _cuts = new DrawVertexUV2DColor[InitialQuads * 4];
    private int _stampCount;
    private int _cutCount;
    private Texture? _atlas;
    private Vector2 _origin;
    private float _density;
    private float _height;

    public SplatterCanvas(IClyde clyde, IPrototypeManager proto)
    {
        _clyde = clyde;
        _unshaded = proto.Index(UnshadedShader).Instance();
        _cut = proto.Index(CutShader).Instance();
        _shade = proto.Index(ShadeShader).InstanceUnique();
    }

    public void Begin(SplatterSheet sheet)
    {
        _stampCount = 0;
        _cutCount = 0;
        _origin = sheet.Origin;
        _density = sheet.Density;
        _height = sheet.Pixels.Y;
    }

    public void Stamp(
        SplatterStamp stamp,
        Vector2 position,
        Vector2 halfSize,
        float angle,
        Color color,
        SplatterSurface surface,
        float strength,
        Vector2 squash)
    {
        if (_stampCount >= MaxQuads || strength <= 0f)
            return;

        _atlas ??= stamp.Atlas;
        if (_atlas != stamp.Atlas)
            return;

        var index = _stampCount * 4;
        if (index + 4 > _field.Length)
        {
            Array.Resize(ref _field, _field.Length * 2);
            Array.Resize(ref _surface, _surface.Length * 2);
        }

        var cos = MathF.Cos(angle);
        var sin = MathF.Sin(angle);
        var center = ToPixels(position);
        var right = new Vector2(cos, -sin) * squash * (halfSize.X * _density);
        var up = new Vector2(-sin, -cos) * squash * (halfSize.Y * _density);
        var uv = stamp.UV;

        SetQuad(_field, index, center, right, up, uv, color.WithAlpha(strength));
        SetQuad(_surface, index, center, right, up, uv, new Color(surface.Moisture, surface.Drag, surface.Opacity, strength));
        _stampCount++;
    }

    public void Cut(Box2 area)
    {
        if (_cutCount >= MaxQuads)
            return;

        var index = _cutCount * 4;
        if (index + 4 > _cuts.Length)
            Array.Resize(ref _cuts, _cuts.Length * 2);

        var half = area.Size / 2f * _density;
        SetQuad(_cuts, index, ToPixels(area.Center), new Vector2(half.X, 0f), new Vector2(0f, -half.Y), new Box2(0f, 0f, 1f, 1f), Color.White);
        _cutCount++;
    }

    public void Render(DrawingHandleWorld handle, SplatterSheet sheet, Vector2 light)
    {
        var size = sheet.Pixels;
        var field = Ensure(sheet.Field, size, "splatter-field");
        var surface = Ensure(sheet.Surface, size, "splatter-surface");
        var shaded = Ensure(sheet.Shaded, size, "splatter-shaded");
        sheet.Field = field;
        sheet.Surface = surface;
        sheet.Shaded = shaded;

        handle.RenderInRenderTarget(field,
            () =>
            {
                handle.SetTransform(Matrix3x2.Identity);
                DrawStamps(handle, _field);
                if (_cutCount == 0)
                    return;

                handle.UseShader(_cut);
                handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList,
                    Texture.White,
                    Indices.AsSpan(0, _cutCount * 6),
                    _cuts.AsSpan(0, _cutCount * 4));
            },
            Empty);

        handle.RenderInRenderTarget(surface,
            () =>
            {
                handle.SetTransform(Matrix3x2.Identity);
                DrawStamps(handle, _surface);
            },
            Empty);

        SetQuad(_page, 0, size / 2f, new Vector2(size.X / 2f, 0f), new Vector2(0f, -size.Y / 2f), new Box2(0f, 0f, 1f, 1f), Color.White);
        _shade.SetParameter("surfaceMap", surface.Texture);
        _shade.SetParameter("origin", (Vector2) (sheet.Origin * SplatterSheet.ReferenceDensity));
        _shade.SetParameter("lightDirection", light);
        _shade.SetParameter("pixelScale", SplatterSheet.ReferenceDensity / (float) sheet.Density);

        handle.RenderInRenderTarget(shaded,
            () =>
            {
                handle.SetTransform(Matrix3x2.Identity);
                handle.UseShader(_shade);
                handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, field.Texture, Indices.AsSpan(0, 6), _page.AsSpan());
            },
            Empty);

        handle.UseShader(null);
    }

    public void Dispose()
    {
        _shade.Dispose();
    }

    private void DrawStamps(DrawingHandleWorld handle, DrawVertexUV2DColor[] vertices)
    {
        if (_stampCount == 0 || _atlas is not { } atlas)
            return;

        handle.UseShader(_unshaded);
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList,
            atlas,
            Indices.AsSpan(0, _stampCount * 6),
            vertices.AsSpan(0, _stampCount * 4));
    }

    private Vector2 ToPixels(Vector2 position)
    {
        return new Vector2((position.X - _origin.X) * _density, _height - (position.Y - _origin.Y) * _density);
    }

    private IRenderTexture Ensure(IRenderTexture? target, Vector2i size, string name)
    {
        if (target != null && target.Size == size)
            return target;

        target?.Dispose();
        return _clyde.CreateRenderTarget(size, new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb), name: name);
    }

    private static void SetQuad(
        DrawVertexUV2DColor[] vertices,
        int index,
        Vector2 center,
        Vector2 right,
        Vector2 up,
        Box2 uv,
        Color color)
    {
        vertices[index] = new DrawVertexUV2DColor(center - right - up, uv.BottomLeft, color);
        vertices[index + 1] = new DrawVertexUV2DColor(center + right - up, uv.BottomRight, color);
        vertices[index + 2] = new DrawVertexUV2DColor(center + right + up, uv.TopRight, color);
        vertices[index + 3] = new DrawVertexUV2DColor(center - right + up, uv.TopLeft, color);
    }

    private static ushort[] BuildIndices()
    {
        var indices = new ushort[MaxQuads * 6];
        for (var quad = 0; quad < MaxQuads; quad++)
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
}
