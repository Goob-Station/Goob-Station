using System.Numerics;

namespace Content.Goobstation.Client.Rendering.Clouds;

public sealed class SmokeSimulation
{
    public const int Resolution = 4;

    private const int Channels = 6;
    private const int DensityChannel = 0;
    private const int VelocityX = 1;
    private const int VelocityY = 2;
    private const int ClearedChannel = 3;
    private const int DragX = 4;
    private const int DragY = 5;

    private const float MaxStepTime = 1f / 40f;
    private const int MaxSteps = 3;

    private const float Spread = 0.45f;
    private const float Growth = 9f;
    private const float Seed = 0.12f;
    private const float FadeTime = 0.9f;
    private const float ClearedDecay = 0.65f;
    private const float VelocitySpread = 0.15f;
    private const float VelocityDecay = 0.9f;
    private const float DragDecay = 0.45f;
    private const float MaxVelocity = 8f;
    private const float MaxDrag = 2f;
    private const float LiveDensity = 0.03f;
    private const float StillLimit = 0.004f;

    private const float WakeRadius = 0.62f;
    private const float WakeResponse = 12f;
    private const float WakeThinning = 1.2f;
    private const float WakeCleared = 0.3f;

    private const float ShotRadius = 0.26f;
    private const float ShotPushRadius = 0.6f;
    private const float ShotPush = 0.5f;

    public readonly Dictionary<Vector2i, Tile> Tiles = new();

    public Box2i Bounds { get; private set; }

    private readonly Func<Vector2i, bool> _isSolid;
    private readonly List<Tile> _live = new();
    private readonly List<Vector2i> _removed = new();

    public SmokeSimulation(Func<Vector2i, bool> isSolid)
    {
        _isSolid = isSolid;
    }

    public void BeginFrame()
    {
        foreach (var tile in Tiles.Values)
        {
            tile.Target = 0f;
        }
    }

    public void Mark(Vector2i index, float density, Color color)
    {
        if (!Tiles.TryGetValue(index, out var tile))
            tile = AddTile(index);

        tile.Target = MathF.Max(tile.Target, density);
        tile.Color = color;
        tile.Solid = false;
    }

    public void RefreshSolids()
    {
        foreach (var tile in Tiles.Values)
        {
            if (tile.Target > 0f)
                continue;

            tile.Solid = _isSolid(tile.Index);
            if (tile.Solid)
                tile.Clear();
        }
    }

    public void Update(float frameTime)
    {
        UpdateTiles();

        frameTime = MathF.Min(frameTime, MaxStepTime * MaxSteps);
        if (frameTime <= 0f)
            return;

        var steps = (int) MathF.Ceiling(frameTime / MaxStepTime);
        for (var i = 0; i < steps; i++)
        {
            Step(frameTime / steps);
        }
    }

    public void AddWake(Vector2 from, Vector2 to, Vector2 velocity, float frameTime)
    {
        var speed = velocity.Length();
        if (speed > MaxVelocity)
            velocity *= MaxVelocity / speed;

        var response = 1f - MathF.Exp(-WakeResponse * frameTime);
        var thinning = 1f - MathF.Exp(-WakeThinning * frameTime);
        foreach (var (tile, cell, offset) in CellsNear(from, to, WakeRadius))
        {
            var weight = 1f - offset.LengthSquared() / (WakeRadius * WakeRadius);
            weight *= weight;
            var data = tile.Data;
            data[cell + VelocityX] += (velocity.X - data[cell + VelocityX]) * weight * response;
            data[cell + VelocityY] += (velocity.Y - data[cell + VelocityY]) * weight * response;
            data[cell + DensityChannel] *= 1f - weight * thinning;
            data[cell + ClearedChannel] = MathF.Max(data[cell + ClearedChannel], weight * WakeCleared);
        }
    }

    public void AddShot(Vector2 from, Vector2 to)
    {
        foreach (var (tile, cell, offset) in CellsNear(from, to, ShotPushRadius))
        {
            var distance = offset.Length();
            var data = tile.Data;
            var cleared = Math.Clamp(1.25f * (1f - distance * distance / (ShotRadius * ShotRadius)), 0f, 1f);
            data[cell + DensityChannel] *= 1f - cleared;
            data[cell + ClearedChannel] = MathF.Max(data[cell + ClearedChannel], cleared);

            if (distance < 0.001f)
                continue;

            var push = 1f - distance * distance / (ShotPushRadius * ShotPushRadius);
            var target = offset / distance * ShotPush;
            data[cell + VelocityX] += (target.X - data[cell + VelocityX]) * push;
            data[cell + VelocityY] += (target.Y - data[cell + VelocityY]) * push;
        }
    }

    private IEnumerable<(Tile Tile, int Cell, Vector2 Offset)> CellsNear(Vector2 from, Vector2 to, float radius)
    {
        var min = Vector2.Min(from, to) - new Vector2(radius, radius);
        var max = Vector2.Max(from, to) + new Vector2(radius, radius);
        var along = to - from;
        var lengthSquared = along.LengthSquared();

        for (var tileY = (int) MathF.Floor(min.Y); tileY <= (int) MathF.Floor(max.Y); tileY++)
        {
            for (var tileX = (int) MathF.Floor(min.X); tileX <= (int) MathF.Floor(max.X); tileX++)
            {
                if (!Tiles.TryGetValue(new Vector2i(tileX, tileY), out var tile) || tile.Solid)
                    continue;

                for (var cell = 0; cell < Resolution * Resolution; cell++)
                {
                    var center = new Vector2(
                        tileX + (cell % Resolution + 0.5f) / Resolution,
                        tileY + (cell / Resolution + 0.5f) / Resolution);
                    var progress = lengthSquared > 0f
                        ? Math.Clamp(Vector2.Dot(center - from, along) / lengthSquared, 0f, 1f)
                        : 0f;
                    var offset = center - from - along * progress;
                    if (offset.LengthSquared() >= radius * radius)
                        continue;

                    tile.Still = false;
                    yield return (tile, cell * Channels, offset);
                }
            }
        }
    }

    private Tile AddTile(Vector2i index)
    {
        var tile = new Tile(index) { Solid = _isSolid(index) };
        Tiles[index] = tile;

        var min = index;
        var max = index + Vector2i.One;
        if (Tiles.Count > 1)
        {
            min = Vector2i.ComponentMin(min, Bounds.BottomLeft);
            max = Vector2i.ComponentMax(max, Bounds.TopRight);
        }

        Bounds = new Box2i(min, max);
        for (var i = 0; i < tile.Neighbors.Length; i++)
        {
            var offset = new Vector2i(i % 3 - 1, i / 3 - 1);
            if (!Tiles.TryGetValue(index + offset, out var neighbor))
                continue;

            tile.Neighbors[i] = neighbor;
            neighbor.Neighbors[tile.Neighbors.Length - 1 - i] = tile;
        }

        return tile;
    }

    private void RemoveTile(Vector2i index)
    {
        if (!Tiles.Remove(index, out var tile))
            return;

        for (var i = 0; i < tile.Neighbors.Length; i++)
        {
            if (tile.Neighbors[i] is { } neighbor && neighbor != tile)
                neighbor.Neighbors[tile.Neighbors.Length - 1 - i] = null;
        }
    }

    private void UpdateTiles()
    {
        _live.Clear();
        foreach (var tile in Tiles.Values)
        {
            tile.Kept = false;
            if (tile.Target > 0f || tile.Peak > LiveDensity)
                _live.Add(tile);
        }

        foreach (var tile in _live)
        {
            for (var i = 0; i < tile.Neighbors.Length; i++)
            {
                var neighbor = tile.Neighbors[i];
                if (neighbor == null)
                {
                    neighbor = AddTile(tile.Index + new Vector2i(i % 3 - 1, i / 3 - 1));
                    neighbor.Color = tile.Color;
                }

                neighbor.Kept = true;
            }
        }

        _removed.Clear();
        foreach (var tile in Tiles.Values)
        {
            if (!tile.Kept)
                _removed.Add(tile.Index);
        }

        foreach (var index in _removed)
        {
            RemoveTile(index);
        }
    }

    private void Step(float time)
    {
        foreach (var tile in Tiles.Values)
        {
            Move(tile, time);
        }

        foreach (var tile in Tiles.Values)
        {
            tile.Swap();
        }

        foreach (var tile in Tiles.Values)
        {
            Settle(tile, time);
        }

        foreach (var tile in Tiles.Values)
        {
            tile.Swap();
        }
    }

    private static void Move(Tile tile, float time)
    {
        if (tile.Solid || tile.IsCalm())
        {
            Array.Copy(tile.Data, tile.Next, tile.Data.Length);
            return;
        }

        var next = tile.Next;
        for (var y = 0; y < Resolution; y++)
        {
            for (var x = 0; x < Resolution; x++)
            {
                var cell = (y * Resolution + x) * Channels;
                var velocityX = tile.Data[cell + VelocityX];
                var velocityY = tile.Data[cell + VelocityY];
                var fromX = x - velocityX * time * Resolution;
                var fromY = y - velocityY * time * Resolution;
                var left = (int) MathF.Floor(fromX);
                var bottom = (int) MathF.Floor(fromY);
                var blendX = fromX - left;
                var blendY = fromY - bottom;

                var a = Fetch(tile, left, bottom, out var dataA);
                var b = Fetch(tile, left + 1, bottom, out var dataB);
                var c = Fetch(tile, left, bottom + 1, out var dataC);
                var d = Fetch(tile, left + 1, bottom + 1, out var dataD);
                for (var channel = 0; channel < Channels; channel++)
                {
                    var low = dataA[a + channel] + (dataB[b + channel] - dataA[a + channel]) * blendX;
                    var high = dataC[c + channel] + (dataD[d + channel] - dataC[c + channel]) * blendX;
                    next[cell + channel] = low + (high - low) * blendY;
                }

                next[cell + ClearedChannel] = tile.Data[cell + ClearedChannel];
                next[cell + DragX] = Math.Clamp(next[cell + DragX] + velocityX * time, -MaxDrag, MaxDrag);
                next[cell + DragY] = Math.Clamp(next[cell + DragY] + velocityY * time, -MaxDrag, MaxDrag);
            }
        }
    }

    private static void Settle(Tile tile, float time)
    {
        if (tile.Solid)
        {
            Array.Clear(tile.Next);
            tile.Peak = 0f;
            tile.Still = true;
            return;
        }

        var cellRate = Resolution * Resolution * time;
        var velocityKept = MathF.Exp(-VelocityDecay * time);
        var dragKept = MathF.Exp(-DragDecay * time);
        var clearedKept = MathF.Exp(-ClearedDecay * time);
        var next = tile.Next;
        var peak = 0f;
        var motion = 0f;
        for (var y = 0; y < Resolution; y++)
        {
            for (var x = 0; x < Resolution; x++)
            {
                var cell = (y * Resolution + x) * Channels;
                var data = tile.Data;
                var a = Fetch(tile, x - 1, y, out var dataA);
                var b = Fetch(tile, x + 1, y, out var dataB);
                var c = Fetch(tile, x, y - 1, out var dataC);
                var d = Fetch(tile, x, y + 1, out var dataD);

                var density = data[cell];
                var open = 1f - data[cell + ClearedChannel];
                density += (dataA[a] + dataB[b] + dataC[c] + dataD[d] - 4f * density) * Spread * open * cellRate;
                if (tile.Target > density)
                    density += (Growth * density + Seed) * (tile.Target - density) * open * time;
                else
                    density -= (density - tile.Target) * time / FadeTime;

                density = Math.Clamp(density, 0f, 1f);
                next[cell] = density;
                peak = MathF.Max(peak, density);

                for (var channel = VelocityX; channel <= VelocityY; channel++)
                {
                    var velocity = data[cell + channel];
                    velocity += (dataA[a + channel] + dataB[b + channel] + dataC[c + channel] + dataD[d + channel] - 4f * velocity)
                        * VelocitySpread * cellRate;
                    next[cell + channel] = velocity * velocityKept;
                    motion = MathF.Max(motion, MathF.Abs(next[cell + channel]));
                }

                next[cell + ClearedChannel] = data[cell + ClearedChannel] * clearedKept;
                next[cell + DragX] = data[cell + DragX] * dragKept;
                next[cell + DragY] = data[cell + DragY] * dragKept;
                motion = MathF.Max(motion, MathF.Max(MathF.Abs(next[cell + DragX]), MathF.Abs(next[cell + DragY])));
            }
        }

        tile.Peak = peak;
        tile.Still = motion < StillLimit;
        if (!tile.Still)
            return;

        for (var cell = 0; cell < next.Length; cell += Channels)
        {
            next[cell + VelocityX] = 0f;
            next[cell + VelocityY] = 0f;
            next[cell + DragX] = 0f;
            next[cell + DragY] = 0f;
        }
    }

    private static int Fetch(Tile tile, int x, int y, out float[] data)
    {
        if (x is >= 0 and < Resolution && y is >= 0 and < Resolution)
        {
            data = tile.Data;
            return (y * Resolution + x) * Channels;
        }

        var tileX = x < 0 ? 0 : x < Resolution ? 1 : 2;
        var tileY = y < 0 ? 0 : y < Resolution ? 1 : 2;
        if (tile.Neighbors[tileY * 3 + tileX] is { Solid: false } neighbor)
        {
            data = neighbor.Data;
            x -= (tileX - 1) * Resolution;
            y -= (tileY - 1) * Resolution;
        }
        else
        {
            data = tile.Data;
        }

        return (Math.Clamp(y, 0, Resolution - 1) * Resolution + Math.Clamp(x, 0, Resolution - 1)) * Channels;
    }

    public sealed class Tile
    {
        public readonly Vector2i Index;
        public readonly Tile?[] Neighbors = new Tile?[9];
        public float[] Data = new float[Resolution * Resolution * Channels];
        public float[] Next = new float[Resolution * Resolution * Channels];
        public Color Color = Color.White;
        public float Target;
        public float Peak;
        public bool Solid;
        public bool Still = true;
        public bool Kept;

        public Tile(Vector2i index)
        {
            Index = index;
            Neighbors[4] = this;
        }

        public float GetDensity(int x, int y)
        {
            return Data[(y * Resolution + x) * Channels];
        }

        public Vector2 GetDrag(int x, int y)
        {
            var cell = (y * Resolution + x) * Channels;
            return new Vector2(Data[cell + DragX], Data[cell + DragY]);
        }

        public bool IsCalm()
        {
            foreach (var neighbor in Neighbors)
            {
                if (neighbor is { Still: false })
                    return false;
            }

            return true;
        }

        public void Swap()
        {
            (Data, Next) = (Next, Data);
        }

        public void Clear()
        {
            Array.Clear(Data);
            Peak = 0f;
            Still = true;
        }
    }
}
