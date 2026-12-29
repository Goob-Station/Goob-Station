using Content.Goobstation.Shared.Splatter;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Splatter;

public sealed class PredictedStain
{
    public EntityUid Grid;
    public Vector2i Tile;
    public Vector2i Face;
    public SplatterDrop Drop;
    public SplatterColor Color;
    public TimeSpan LandTime;
    public TimeSpan? Landed;
}

public sealed partial class SplatterPredictionSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    private const int PixelsPerTile = 32;
    private const int MatchDistance = 8;

    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(3);

    private readonly List<PredictedStain> _stains = new();

    public IReadOnlyList<PredictedStain> Stains => _stains;

    public int Revision { get; private set; }

    public override void Shutdown()
    {
        base.Shutdown();

        _stains.Clear();
    }

    public void Add(EntityUid grid, Vector2i tile, Vector2i face, SplatterDrop drop, SplatterColor color, TimeSpan landTime)
    {
        _stains.Add(new PredictedStain
        {
            Grid = grid,
            Tile = tile,
            Face = face,
            Drop = drop with { Time = landTime },
            Color = color,
            LandTime = landTime,
        });
    }

    public TimeSpan? Confirm(EntityUid grid, Vector2i tile, Vector2i face, SplatterDrop drop)
    {
        for (var i = 0; i < _stains.Count; i++)
        {
            var stain = _stains[i];
            if (stain.Grid != grid || stain.Face != face || !Matches(stain, tile, drop))
                continue;

            RemoveAt(i);
            return stain.Landed;
        }

        return null;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_stains.Count == 0)
            return;

        var now = _timing.CurTime;
        for (var i = _stains.Count - 1; i >= 0; i--)
        {
            var stain = _stains[i];
            if (now >= stain.LandTime + Lifetime || TerminatingOrDeleted(stain.Grid))
            {
                RemoveAt(i);
                continue;
            }

            if (stain.Landed != null || now < stain.LandTime)
                continue;

            stain.Landed = _timing.RealTime;
            Revision++;
        }
    }

    private void RemoveAt(int index)
    {
        _stains[index] = _stains[^1];
        _stains.RemoveAt(_stains.Count - 1);
        Revision++;
    }

    private static bool Matches(PredictedStain stain, Vector2i tile, SplatterDrop drop)
    {
        var predicted = stain.Drop;
        if (drop.Shape != predicted.Shape
            || drop.Variant != predicted.Variant
            || drop.Shade != predicted.Shade
            || drop.Size != predicted.Size)
            return false;

        var x = (tile.X - stain.Tile.X) * PixelsPerTile + drop.X - predicted.X;
        var y = (tile.Y - stain.Tile.Y) * PixelsPerTile + drop.Y - predicted.Y;
        return Math.Abs(x) <= MatchDistance && Math.Abs(y) <= MatchDistance;
    }
}
