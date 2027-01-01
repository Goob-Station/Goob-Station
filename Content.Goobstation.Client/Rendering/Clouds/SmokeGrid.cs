using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Goobstation.Client.Rendering.Clouds;

public sealed class SmokeGrid : IDisposable
{
    private const int FieldSize = 256;

    public readonly SmokeSimulation Simulation;
    public readonly TileField Field = new(FieldSize, SmokeSimulation.Resolution, true);

    private readonly Dictionary<EntityUid, (Vector2 Position, uint Frame)> _movers = new();
    private readonly List<EntityUid> _gone = new();
    private uint _frame;

    public SmokeGrid(Func<Vector2i, bool> isSolid, ShaderInstance shader)
    {
        Simulation = new SmokeSimulation(isSolid);
        Field.Shader = shader;
    }

    public bool TryTrack(EntityUid uid, Vector2 position, out Vector2 previous)
    {
        var known = _movers.TryGetValue(uid, out var last);
        previous = last.Position;
        _movers[uid] = (position, _frame);
        return known;
    }

    public void EndTracking()
    {
        _gone.Clear();
        foreach (var (uid, mover) in _movers)
        {
            if (mover.Frame != _frame)
                _gone.Add(uid);
        }

        foreach (var uid in _gone)
        {
            _movers.Remove(uid);
        }

        _frame++;
    }

    public void Dispose()
    {
        Field.Dispose();
    }
}
