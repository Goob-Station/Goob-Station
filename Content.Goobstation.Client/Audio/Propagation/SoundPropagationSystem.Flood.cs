using Content.Goobstation.Shared.Audio;
using Content.Shared.Buckle.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Content.Shared.Movement.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Audio.Propagation;

public sealed partial class SoundPropagationSystem
{
    [Dependency] private SharedRoofSystem _roof = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private EntityQuery<AcousticMaterialComponent> _materialQuery = default!;
    [Dependency] private EntityQuery<DoorComponent> _doorQuery = default!;
    [Dependency] private EntityQuery<EntityStorageComponent> _storageQuery = default!;
    [Dependency] private EntityQuery<FootstepModifierComponent> _footstepQuery = default!;
    [Dependency] private EntityQuery<OccluderComponent> _occluderQuery = default!;
    [Dependency] private EntityQuery<RoofComponent> _roofQuery = default!;
    [Dependency] private EntityQuery<StrapComponent> _strapQuery = default!;

    private static readonly ProtoId<TagPrototype> WindowTag = "Window";
    private static readonly ProtoId<TagPrototype> DirectionalWindowTag = "DirectionalWindow";
    private static readonly ProtoId<SoundCollectionPrototype> CarpetFootsteps = "FootstepCarpet";

    private const int Radius = 20;
    private const int Size = Radius * 2 + 1;

    private const int StepCost = 12;
    private const int DiagonalCost = 17;
    private const int WallCost = 250;
    private const int DoorCost = 180;
    private const int WindowCost = 150;
    private const int ThinWindowCost = 40;
    private const int MaxCost = 1000;
    private const int Unreached = int.MaxValue;

    private const float FurnitureAbsorption = 0.5f;
    private const float CarpetAbsorption = 0.6f;

    private readonly int[] _cost = new int[Size * Size];
    private readonly int[] _barrier = new int[Size * Size];
    private readonly bool[] _inRoom = new bool[Size * Size];
    private readonly bool[] _scanned = new bool[Size * Size];
    private readonly bool[] _doorway = new bool[Size * Size];
    private readonly float[] _absorption = new float[Size * Size];
    private readonly List<int>[] _buckets = CreateBuckets();

    private static readonly Vector2i[] Neighbors =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
    };

    private static List<int>[] CreateBuckets()
    {
        var buckets = new List<int>[MaxCost + 1];
        for (var i = 0; i < buckets.Length; i++)
        {
            buckets[i] = new List<int>();
        }

        return buckets;
    }

    private static bool InWindow(Vector2i offset)
    {
        return Math.Abs(offset.X) <= Radius && Math.Abs(offset.Y) <= Radius;
    }

    private static int ToIndex(Vector2i offset)
    {
        return (offset.Y + Radius) * Size + offset.X + Radius;
    }

    private static Vector2i ToOffset(int index)
    {
        return new Vector2i(index % Size - Radius, index / Size - Radius);
    }

    private void Flood(Entity<MapGridComponent> grid)
    {
        Array.Fill(_cost, Unreached);
        Array.Clear(_barrier);
        Array.Clear(_inRoom);
        Array.Clear(_scanned);
        Array.Clear(_doorway);
        Array.Clear(_absorption);

        var start = ToIndex(Vector2i.Zero);
        Scan(grid, start);
        _cost[start] = 0;
        _barrier[start] = 0;
        _inRoom[start] = true;
        _buckets[0].Add(start);

        for (var cost = 0; cost <= MaxCost; cost++)
        {
            var bucket = _buckets[cost];
            for (var i = 0; i < bucket.Count; i++)
            {
                if (_cost[bucket[i]] == cost)
                    Spread(grid, bucket[i], cost);
            }

            bucket.Clear();
        }

        Room = MeasureRoom(grid);
    }

    private void Spread(Entity<MapGridComponent> grid, int index, int cost)
    {
        var offset = ToOffset(index);
        for (var i = 0; i < Neighbors.Length; i++)
        {
            var direction = Neighbors[i];
            var next = offset + direction;
            if (!InWindow(next))
                continue;

            var diagonal = i >= 4;
            if (diagonal && (IsBlocked(grid, offset + new Vector2i(direction.X, 0)) ||
                             IsBlocked(grid, offset + new Vector2i(0, direction.Y))))
                continue;

            var nextIndex = ToIndex(next);
            Scan(grid, nextIndex);

            var nextCost = cost + (diagonal ? DiagonalCost : StepCost) + _barrier[nextIndex];
            if (nextCost > MaxCost || nextCost >= _cost[nextIndex])
                continue;

            _cost[nextIndex] = nextCost;
            _inRoom[nextIndex] = _inRoom[index] && _barrier[nextIndex] == 0 && !_doorway[nextIndex];
            _buckets[nextCost].Add(nextIndex);
        }
    }

    private bool IsBlocked(Entity<MapGridComponent> grid, Vector2i offset)
    {
        var index = ToIndex(offset);
        Scan(grid, index);
        return _barrier[index] > 0;
    }

    private void Scan(Entity<MapGridComponent> grid, int index)
    {
        if (_scanned[index])
            return;

        _scanned[index] = true;
        var barrier = 0;
        var absorption = 0f;
        var anchored = _map.GetAnchoredEntities(grid, _origin + ToOffset(index));
        while (anchored.MoveNext(out var anchoredUid))
        {
            var uid = anchoredUid.Value;
            var isDoor = _doorQuery.TryComp(uid, out var door);
            var isOpen = isDoor && door!.State is DoorState.Open or DoorState.Opening;
            _doorway[index] |= isDoor;

            if (_materialQuery.TryComp(uid, out var material))
            {
                if (!isOpen)
                    barrier = Math.Max(barrier, (int) (material.Muffling / OcclusionPerCost));

                absorption = MathF.Max(absorption, material.Absorption);
                continue;
            }

            if (!isOpen)
                barrier = Math.Max(barrier, GetBarrier(uid, isDoor));

            absorption = MathF.Max(absorption, GetAbsorption(uid));
        }

        _barrier[index] = Math.Min(barrier, MaxCost);
        _absorption[index] = absorption;
    }

    private int GetBarrier(EntityUid uid, bool isDoor)
    {
        if (isDoor)
            return DoorCost;

        if (_occluderQuery.TryComp(uid, out var occluder) && occluder.Enabled)
            return WallCost;

        if (_tag.HasTag(uid, DirectionalWindowTag))
            return ThinWindowCost;

        return _tag.HasTag(uid, WindowTag) ? WindowCost : 0;
    }

    private float GetAbsorption(EntityUid uid)
    {
        if (_footstepQuery.TryComp(uid, out var footstep)
            && footstep.FootstepSoundCollection is SoundCollectionSpecifier collection
            && collection.Collection == CarpetFootsteps)
            return CarpetAbsorption;

        return _strapQuery.HasComp(uid) || _storageQuery.HasComp(uid) ? FurnitureAbsorption : 0f;
    }

    private AcousticRoom MeasureRoom(Entity<MapGridComponent> grid)
    {
        var area = 0;
        var edges = 0;
        var exposed = 0;
        var absorption = 0f;
        var hasRoof = _roofQuery.TryComp(grid, out var roof);

        for (var index = 0; index < _inRoom.Length; index++)
        {
            if (!_inRoom[index])
                continue;

            area++;
            absorption += _absorption[index];

            var offset = ToOffset(index);
            var tile = _origin + offset;
            if (!_map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef)
                || tileRef.Tile.IsEmpty
                || hasRoof && !_roof.IsRooved((grid.Owner, grid.Comp, roof!), tile))
                exposed++;

            for (var i = 0; i < 4; i++)
            {
                var next = offset + Neighbors[i];
                if (!InWindow(next) || !_inRoom[ToIndex(next)])
                    edges++;
            }
        }

        return new AcousticRoom(
            area,
            edges * edges / (16f * area),
            absorption / area,
            (float) exposed / area);
    }
}
