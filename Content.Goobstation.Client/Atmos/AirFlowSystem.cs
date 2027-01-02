using System.Numerics;
using Content.Goobstation.Shared.Atmos;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Atmos;

public sealed partial class AirFlowSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan Memory = TimeSpan.FromSeconds(1.25);

    private const float Smoothing = 1.5f;
    private const float MinFlow = 0.02f;
    private const float FullDustFlow = 0.25f;
    private const float DustRiseTime = 5f;
    private const float DustFallTime = 4f;

    private readonly Dictionary<EntityUid, Dictionary<Vector2i, Flow>> _grids = new();
    private readonly List<Vector2i> _finished = new();
    private readonly List<EntityUid> _emptyGrids = new();

    public bool AnyFlow => _grids.Count > 0;

    public IReadOnlyDictionary<Vector2i, Flow>? GetFlows(EntityUid grid)
    {
        return _grids.GetValueOrDefault(grid);
    }

    [SubscribeNetworkEvent]
    private void OnAirFlow(AirFlowEvent args)
    {
        if (!TryGetEntity(args.Grid, out var grid))
            return;

        if (!_grids.TryGetValue(grid.Value, out var flows))
            _grids[grid.Value] = flows = new Dictionary<Vector2i, Flow>();

        foreach (var (chunk, tiles) in args.Chunks)
        {
            foreach (var packed in tiles)
            {
                var (relative, velocity) = AirFlow.Unpack(packed);
                var tile = chunk * AirFlow.ChunkSize + relative;
                if (!flows.TryGetValue(tile, out var flow))
                    flows[tile] = flow = new Flow();

                flow.Target = velocity;
                flow.Until = _timing.RealTime + Memory;
            }
        }
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_grids.Count == 0)
            return;

        var blend = 1f - MathF.Exp(-Smoothing * frameTime);
        _emptyGrids.Clear();
        foreach (var (grid, flows) in _grids)
        {
            _finished.Clear();
            foreach (var (tile, flow) in flows)
            {
                var expired = _timing.RealTime >= flow.Until;
                flow.Velocity = Vector2.Lerp(flow.Velocity, expired ? Vector2.Zero : flow.Target, blend);
                var dust = expired ? 0f : MathF.Min(flow.Velocity.Length() / FullDustFlow, 1f);
                flow.Dust = dust > flow.Dust
                    ? MathF.Min(flow.Dust + frameTime / DustRiseTime, dust)
                    : MathF.Max(flow.Dust - frameTime / DustFallTime, dust);

                if (expired && flow.Dust <= 0f && flow.Velocity.LengthSquared() < MinFlow * MinFlow)
                    _finished.Add(tile);
            }

            foreach (var tile in _finished)
            {
                flows.Remove(tile);
            }

            if (flows.Count == 0 || !Exists(grid))
                _emptyGrids.Add(grid);
        }

        foreach (var grid in _emptyGrids)
        {
            _grids.Remove(grid);
        }
    }

    public sealed class Flow
    {
        public Vector2 Velocity;
        public Vector2 Target;
        public float Dust;
        public TimeSpan Until;
    }
}
