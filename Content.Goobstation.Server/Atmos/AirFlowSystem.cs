using System.Numerics;
using Content.Goobstation.Shared.Atmos;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Chunking;
using Microsoft.Extensions.ObjectPool;
using Robust.Server.Player;
using Robust.Shared.Enums;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Atmos;

public sealed partial class AirFlowSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private ChunkingSystem _chunking = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan SpaceInterval = TimeSpan.FromSeconds(1);

    private const int Range = 60;
    private const float FarStrength = 0.4f;
    private const float MinMovement = 2f;
    private const float MaxMovement = 120f;
    private const float MinFlow = 0.04f;

    private readonly Dictionary<EntityUid, Dictionary<Vector2i, (Vector2i Direction, int Distance)>> _spaceFlows = new();
    private readonly Dictionary<Vector2i, Vector2> _flows = new();
    private readonly Dictionary<NetEntity, Dictionary<Vector2i, ushort[]>> _packed = new();
    private readonly Dictionary<Vector2i, List<ushort>> _chunks = new();

    private readonly ObjectPool<HashSet<Vector2i>> _indexPool =
        new DefaultObjectPool<HashSet<Vector2i>>(new DefaultPooledObjectPolicy<HashSet<Vector2i>>(), 64);

    private readonly ObjectPool<Dictionary<NetEntity, HashSet<Vector2i>>> _viewerPool =
        new DefaultObjectPool<Dictionary<NetEntity, HashSet<Vector2i>>>(
            new DefaultPooledObjectPolicy<Dictionary<NetEntity, HashSet<Vector2i>>>(), 64);

    private TimeSpan _nextUpdate;
    private TimeSpan _nextSpaceUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + Interval;
        _packed.Clear();
        if (_timing.CurTime >= _nextSpaceUpdate)
        {
            _nextSpaceUpdate = _timing.CurTime + SpaceInterval;
            _spaceFlows.Clear();
        }

        foreach (var session in _player.Sessions)
        {
            if (session.Status != SessionStatus.InGame)
                continue;

            var viewed = _chunking.GetChunksForSession(session, AirFlow.ChunkSize, _indexPool, _viewerPool);
            foreach (var (grid, indices) in viewed)
            {
                if (!_packed.TryGetValue(grid, out var packed))
                    _packed[grid] = packed = PackFlows(GetEntity(grid));

                var visible = new Dictionary<Vector2i, ushort[]>();
                foreach (var index in indices)
                {
                    if (packed.TryGetValue(index, out var tiles))
                        visible[index] = tiles;
                }

                if (visible.Count > 0)
                    RaiseNetworkEvent(new AirFlowEvent(grid, visible), session);

                indices.Clear();
                _indexPool.Return(indices);
            }

            viewed.Clear();
            _viewerPool.Return(viewed);
        }

        _atmosphere.DecayAirMovement();
    }

    private Dictionary<Vector2i, ushort[]> PackFlows(EntityUid grid)
    {
        if (!_spaceFlows.TryGetValue(grid, out var spaceFlows))
        {
            _spaceFlows[grid] = spaceFlows = new Dictionary<Vector2i, (Vector2i Direction, int Distance)>();
            _atmosphere.GetFlowToSpace(grid, Range, spaceFlows);
        }

        _flows.Clear();
        foreach (var (tile, (direction, distance)) in spaceFlows)
        {
            var strength = MathHelper.Lerp(1f, FarStrength, distance / (float) Range);
            _flows[tile] = Vector2.Normalize(new Vector2(direction.X, direction.Y)) * strength;
        }

        if (_atmosphere.GetAirMovement(grid) is { } movements)
        {
            foreach (var (tile, movement) in movements)
            {
                var amount = movement.Length();
                if (amount <= MinMovement)
                    continue;

                var strength = Math.Clamp(MathF.Log(amount / MinMovement) / MathF.Log(MaxMovement / MinMovement), 0f, 1f);
                _flows[tile] = _flows.GetValueOrDefault(tile) + movement / amount * strength;
            }
        }

        _chunks.Clear();
        foreach (var (tile, flow) in _flows)
        {
            if (flow.LengthSquared() < MinFlow * MinFlow)
                continue;

            var chunk = new Vector2i(
                (int) MathF.Floor(tile.X / (float) AirFlow.ChunkSize),
                (int) MathF.Floor(tile.Y / (float) AirFlow.ChunkSize));
            if (!_chunks.TryGetValue(chunk, out var tiles))
                _chunks[chunk] = tiles = new List<ushort>();

            tiles.Add(AirFlow.Pack(tile - chunk * AirFlow.ChunkSize, flow));
        }

        var packed = new Dictionary<Vector2i, ushort[]>(_chunks.Count);
        foreach (var (chunk, tiles) in _chunks)
        {
            packed[chunk] = tiles.ToArray();
        }

        return packed;
    }
}
