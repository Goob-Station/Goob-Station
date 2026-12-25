using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Goobstation.Client.Splatter;

public sealed class SplatterSheet : IDisposable
{
    public const int ReferenceDensity = EyeManager.PixelsPerMeter;

    private const int CellSize = 4;
    private const int MaxPixels = 1536;
    private const int MinDensity = 4;

    public IRenderTexture? Field;
    public IRenderTexture? Surface;
    public IRenderTexture? Shaded;

    public Vector2i Origin;
    public Vector2i Tiles;
    public int Density = ReferenceDensity;
    public int Key;
    public bool Valid;
    public TimeSpan LastUsed;

    public Vector2i Pixels => Tiles * Density;

    public Box2 Bounds => Box2.FromDimensions(Origin, Tiles);

    public void Fit(Box2 view)
    {
        var needed = new Vector2i(CellCount(view.Width), CellCount(view.Height)) * CellSize;
        var spare = Tiles - needed;
        if (spare.X < 0 || spare.Y < 0 || spare.X > CellSize || spare.Y > CellSize)
        {
            Tiles = needed;
            Density = ReferenceDensity;
            while (Density > MinDensity && Math.Max(Tiles.X, Tiles.Y) * Density > MaxPixels)
            {
                Density /= 2;
            }
        }

        Origin = new Vector2i(CellFloor(view.Left), CellFloor(view.Bottom));
    }

    public bool Contains(Vector2i tile, int margin)
    {
        return tile.X >= Origin.X - margin
            && tile.Y >= Origin.Y - margin
            && tile.X < Origin.X + Tiles.X + margin
            && tile.Y < Origin.Y + Tiles.Y + margin;
    }

    public UIBox2 Region(Vector2i tile)
    {
        return UIBox2.FromDimensions((tile.X - Origin.X) * Density,
            (Origin.Y + Tiles.Y - 1 - tile.Y) * Density,
            Density,
            Density);
    }

    public static Vector2i TileAt(Vector2 position)
    {
        return new Vector2i((int) MathF.Floor(position.X), (int) MathF.Floor(position.Y));
    }

    public void Dispose()
    {
        Field?.Dispose();
        Surface?.Dispose();
        Shaded?.Dispose();
        Field = null;
        Surface = null;
        Shaded = null;
        Valid = false;
    }

    private static int CellCount(float length)
    {
        return (int) MathF.Ceiling(length / CellSize) + 1;
    }

    private static int CellFloor(float position)
    {
        return (int) MathF.Floor(position / CellSize) * CellSize;
    }
}

public sealed class SplatterSheetCache : IDisposable
{
    private readonly Dictionary<EntityUid, SplatterSheet> _sheets = new();
    private readonly List<EntityUid> _expired = new();

    public SplatterSheet Get(EntityUid grid)
    {
        if (_sheets.TryGetValue(grid, out var sheet))
            return sheet;

        sheet = new SplatterSheet();
        _sheets[grid] = sheet;
        return sheet;
    }

    public void Prune(TimeSpan now, TimeSpan lifetime)
    {
        _expired.Clear();
        foreach (var (grid, sheet) in _sheets)
        {
            if (now - sheet.LastUsed > lifetime)
                _expired.Add(grid);
        }

        foreach (var grid in _expired)
        {
            _sheets[grid].Dispose();
            _sheets.Remove(grid);
        }
    }

    public void Dispose()
    {
        foreach (var sheet in _sheets.Values)
        {
            sheet.Dispose();
        }

        _sheets.Clear();
    }
}
