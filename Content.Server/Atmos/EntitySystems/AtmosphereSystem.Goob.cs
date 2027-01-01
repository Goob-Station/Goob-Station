using System.Numerics;
using Content.Goobstation.Common.Atmos;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.Piping.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Throwing;

namespace Content.Server.Atmos.EntitySystems;

public sealed partial class AtmosphereSystem
{
    [Dependency] private readonly ThrowingSystem _throwing = default!;
    [Dependency] private readonly AtmosDeviceSystem _atmosDeviceSys = default!;

    private readonly Dictionary<TileAtmosphere, int> _spaceDistances = new();
    private readonly Queue<TileAtmosphere> _spaceQueue = new();

    private const float MinAirMovement = 0.5f;
    private const float AirMovementDecay = 0.5f;

    private readonly Dictionary<EntityUid, Dictionary<Vector2i, Vector2>> _airMovement = new();
    private readonly List<EntityUid> _stillGrids = new();
    private readonly List<Vector2i> _stillTiles = new();

    public IReadOnlyDictionary<Vector2i, Vector2>? GetAirMovement(EntityUid grid)
    {
        return _airMovement.GetValueOrDefault(grid);
    }

    public void DecayAirMovement()
    {
        _stillGrids.Clear();
        foreach (var (grid, tiles) in _airMovement)
        {
            _stillTiles.Clear();
            foreach (var (tile, movement) in tiles)
            {
                var remaining = movement * AirMovementDecay;
                if (remaining.LengthSquared() < MinAirMovement * MinAirMovement)
                    _stillTiles.Add(tile);
                else
                    tiles[tile] = remaining;
            }

            foreach (var tile in _stillTiles)
            {
                tiles.Remove(tile);
            }

            if (tiles.Count == 0 || !Exists(grid))
                _stillGrids.Add(grid);
        }

        foreach (var grid in _stillGrids)
        {
            _airMovement.Remove(grid);
        }
    }

    private void ReportAirMovement(TileAtmosphere tile, TileAtmosphere other, AtmosDirection direction)
    {
        if (tile.AirArchived == null || other.AirArchived == null)
            return;

        var difference = tile.AirArchived.TotalMoles - other.AirArchived.TotalMoles;
        if (MathF.Abs(difference) < MinAirMovement)
            return;

        AddAirMovement(tile, direction, difference);
        AddAirMovement(other, direction, difference);
    }

    private void AddAirMovement(TileAtmosphere tile, AtmosDirection direction, float amount)
    {
        if (!_airMovement.TryGetValue(tile.GridIndex, out var tiles))
            _airMovement[tile.GridIndex] = tiles = new Dictionary<Vector2i, Vector2>();

        var step = direction.CardinalToIntVec();
        tiles[tile.GridIndices] = tiles.GetValueOrDefault(tile.GridIndices) + new Vector2(step.X, step.Y) * amount;
    }

    private void ReportAirRush(TileAtmosphere tile)
    {
        if (MonstermosEqualization
            && tile.PressureDifference >= MinAirMovement
            && (tile.PressureDirection is AtmosDirection.North or AtmosDirection.South or AtmosDirection.East or AtmosDirection.West))
            AddAirMovement(tile, tile.PressureDirection, tile.PressureDifference);

        if (tile.Hotspot.Valid || tile.PressureDifference <= 0f)
            return;

        var ev = new AirRushEvent(tile.GridIndices, tile.PressureDifference);
        RaiseLocalEvent(tile.GridIndex, ref ev);
    }

    public void GetFlowToSpace(
        Entity<GridAtmosphereComponent?> grid,
        int range,
        Dictionary<Vector2i, (Vector2i Direction, int Distance)> flows)
    {
        flows.Clear();
        if (!Resolve(grid, ref grid.Comp, false))
            return;

        _spaceDistances.Clear();
        _spaceQueue.Clear();
        foreach (var tile in grid.Comp.MapTiles)
        {
            if (!tile.Space)
                continue;

            _spaceDistances[tile] = 0;
            _spaceQueue.Enqueue(tile);
        }

        while (_spaceQueue.TryDequeue(out var tile))
        {
            var distance = _spaceDistances[tile] + 1;
            if (distance > range)
                continue;

            foreach (var adjacent in tile.AdjacentTiles)
            {
                if (adjacent != null && _spaceDistances.TryAdd(adjacent, distance))
                    _spaceQueue.Enqueue(adjacent);
            }
        }

        foreach (var (tile, distance) in _spaceDistances)
        {
            var direction = Vector2i.Zero;
            var fallback = Vector2i.Zero;
            for (var i = 0; i < Atmospherics.Directions; i++)
            {
                if (tile.AdjacentTiles[i] is not { } adjacent
                    || !_spaceDistances.TryGetValue(adjacent, out var other)
                    || other == distance
                    || distance > 0 && other > distance)
                    continue;

                var step = ((AtmosDirection) (1 << i)).CardinalToIntVec();
                if (distance == 0)
                    step = -step;

                direction += step;
                fallback = step;
            }

            if (direction == Vector2i.Zero)
                direction = fallback;

            if (direction != Vector2i.Zero)
                flows[tile.GridIndices] = (direction, distance);
        }
    }
}
