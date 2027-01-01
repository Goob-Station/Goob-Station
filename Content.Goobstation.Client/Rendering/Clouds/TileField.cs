using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Graphics;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Goobstation.Client.Rendering.Clouds;

public sealed class TileField : IDisposable
{
    private readonly int _size;
    private readonly int _resolution;
    private readonly Rgba32[] _pixels;
    private readonly Rgba32[]? _flowPixels;
    private OwnedTexture? _texture;
    private OwnedTexture? _flowTexture;

    public Box2i Region { get; private set; }

    public ShaderInstance? Shader;

    public TimeSpan LastUsed;

    public TileField(int size = 128, int resolution = 1, bool hasFlow = false)
    {
        _size = size;
        _resolution = resolution;
        _pixels = new Rgba32[size * size];
        if (hasFlow)
            _flowPixels = new Rgba32[size * size];
    }

    public void Begin(Box2 localArea)
    {
        var center = localArea.Center;
        var limit = _size / _resolution;
        var width = Math.Min(limit, (int) MathF.Ceiling(localArea.Width) + 2);
        var height = Math.Min(limit, (int) MathF.Ceiling(localArea.Height) + 2);
        var bottomLeft = new Vector2i((int) MathF.Floor(center.X - (width / 2f)), (int) MathF.Floor(center.Y - (height / 2f)));
        Region = new Box2i(bottomLeft, bottomLeft + new Vector2i(width, height));
        Array.Clear(_pixels);
        if (_flowPixels != null)
            Array.Clear(_flowPixels);
    }

    public bool Contains(Vector2i tile)
        => tile.X >= Region.Left && tile.X < Region.Right && tile.Y >= Region.Bottom && tile.Y < Region.Top;

    public void Set(Vector2i tile, Rgba32 value)
    {
        if (Contains(tile))
            _pixels[Index(tile, 0, 0)] = value;
    }

    public void Set(Vector2i tile, int x, int y, Rgba32 value, Rgba32 flow)
    {
        if (!Contains(tile))
            return;

        var index = Index(tile, x, y);
        _pixels[index] = value;
        if (_flowPixels != null)
            _flowPixels[index] = flow;
    }

    private int Index(Vector2i tile, int x, int y)
        => ((_size + (tile.Y - Region.Top) * _resolution + y) * _size) + (tile.X - Region.Left) * _resolution + x;

    public void Upload(IClyde clyde, Matrix3x2 gridWorldMatrix, float tileSize, Box2Rotated worldBounds)
    {
        UploadPixels(clyde, ref _texture, _pixels);
        if (_flowPixels != null)
            UploadPixels(clyde, ref _flowTexture, _flowPixels);

        if (Shader == null)
            return;

        var origin = Vector2.Transform(new Vector2(Region.Left, Region.Top) * tileSize, gridWorldMatrix);
        var axisX = Vector2.TransformNormal(new Vector2(tileSize, 0f), gridWorldMatrix);
        var axisY = Vector2.TransformNormal(new Vector2(0f, -tileSize), gridWorldMatrix);
        worldBounds.GetCorners(out var bottomLeft, out var bottomRight, out _, out var topLeft);

        Shader.SetParameter("FIELD", _texture);
        if (_flowTexture != null)
            Shader.SetParameter("FLOW", _flowTexture);

        Shader.SetParameter("fieldOrigin", origin);
        Shader.SetParameter("fieldAxisX", axisX);
        Shader.SetParameter("fieldAxisY", axisY);
        Shader.SetParameter("fieldMin", new Vector2(Region.Left, Region.Top));
        Shader.SetParameter("fieldSize", _size / (float) _resolution);
        Shader.SetParameter("worldOrigin", bottomLeft);
        Shader.SetParameter("worldAxisX", bottomRight - bottomLeft);
        Shader.SetParameter("worldAxisY", topLeft - bottomLeft);
    }

    private void UploadPixels(IClyde clyde, [NotNull] ref OwnedTexture? texture, Rgba32[] pixels)
    {
        var size = new Vector2i(_size, _size);
        texture ??= clyde.CreateBlankTexture<Rgba32>(size,
            "tile-field",
            new TextureLoadParameters
            {
                SampleParameters = new TextureSampleParameters { Filter = true },
                Srgb = false,
            });

        texture.SetSubImage<Rgba32>(Vector2i.Zero, size, pixels);
    }

    public void Dispose()
    {
        _texture?.Dispose();
        _texture = null;
        _flowTexture?.Dispose();
        _flowTexture = null;
    }
}
