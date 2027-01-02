using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Rendering.Clouds;

public sealed class CloudLayer(ProtoId<ShaderPrototype> shader, float fadeIn, float fadeOut) : IDisposable
{
    public readonly ProtoId<ShaderPrototype> Shader = shader;
    public readonly Dictionary<EntityUid, Dictionary<Vector2i, Cell>> Grids = new();
    public readonly Dictionary<EntityUid, TileField> Fields = new();

    private readonly List<Vector2i> _fadedTiles = new();
    private readonly List<EntityUid> _emptyGrids = new();

    public void BeginFrame()
    {
        foreach (var cells in Grids.Values)
        {
            foreach (var cell in cells.Values)
            {
                cell.Target = 0f;
            }
        }
    }

    public void Mark(EntityUid grid, Vector2i tile, float density, Color color)
    {
        if (!Grids.TryGetValue(grid, out var cells))
            Grids[grid] = cells = new Dictionary<Vector2i, Cell>();

        if (!cells.TryGetValue(tile, out var cell))
            cells[tile] = cell = new Cell();

        cell.Target = MathF.Max(cell.Target, density);
        cell.Color = color;
    }

    public void Step(float frameTime)
    {
        _emptyGrids.Clear();
        foreach (var (grid, cells) in Grids)
        {
            _fadedTiles.Clear();
            foreach (var (tile, cell) in cells)
            {
                var rate = cell.Target > cell.Density ? fadeIn : fadeOut;
                cell.Density += (cell.Target - cell.Density) * (1f - MathF.Exp(-frameTime / rate));
                if (cell.Target <= 0f && cell.Density < 0.01f)
                    _fadedTiles.Add(tile);
            }

            foreach (var tile in _fadedTiles)
            {
                cells.Remove(tile);
            }

            if (cells.Count == 0)
                _emptyGrids.Add(grid);
        }

        foreach (var grid in _emptyGrids)
        {
            Grids.Remove(grid);
        }
    }

    public void Dispose()
    {
        foreach (var field in Fields.Values)
        {
            field.Dispose();
        }

        Fields.Clear();
        Grids.Clear();
    }

    public sealed class Cell
    {
        public float Density;
        public float Target;
        public Color Color;
    }
}
