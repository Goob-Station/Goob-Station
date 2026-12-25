using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Goobstation.Common.Footprints;
using Content.Goobstation.Server.Stains;
using Content.Goobstation.Shared.Splatter;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids;
using Content.Shared.GameTicking;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Splatter;

public sealed partial class SplatterSystem : SharedSplatterSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedPuddleSystem _puddle = default!;
    [Dependency] private StainSystem _stains = default!;

    private static readonly EntProtoId SplatterPrototype = "Splatter";

    private const float PaletteTolerance = 0.04f;
    private const float LandingStainRadius = 0.3f;
    private const float LandingStainAmount = 0.35f;

    private readonly List<PendingSplat> _pending = new();

    private EntityQuery<SplatterComponent> _splatterQuery;

    private readonly record struct PendingSplat(
        TimeSpan Time,
        EntityUid Grid,
        Vector2i Tile,
        Vector2i Face,
        SplatterDrop Drop,
        SplatterColor Color,
        Solution Solution,
        EntityUid Source);

    public override void Initialize()
    {
        base.Initialize();

        _splatterQuery = GetEntityQuery<SplatterComponent>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        ProcessPending(_timing.CurTime);
    }

    [SubscribeLocalEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _pending.Clear();
    }

    [SubscribeLocalEvent]
    private void OnClean(Entity<SplatterComponent> ent, ref FootprintCleanEvent args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        QueueDel(ent);

        if (!_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var solutionEnt, out var solution)
            || solution.Volume <= FixedPoint2.Zero)
            return;

        var spill = _solution.SplitSolution(solutionEnt.Value, solution.Volume);
        _puddle.TrySpillAt(Transform(ent).Coordinates, spill, out _, false);
    }

    protected override void Dispatch(
        SplatterSpray spray,
        SplatterSprayEvent ev,
        SplatterColor color,
        List<SplatterLanding> landings)
    {
        var now = _timing.CurTime;
        foreach (var landing in landings)
        {
            _pending.Add(new PendingSplat(now + TimeSpan.FromSeconds(landing.Time),
                landing.Grid,
                landing.Tile,
                landing.Face,
                landing.Drop,
                color,
                landing.Solution,
                spray.Source));
        }

        if (ev.Flights.Count > 0 || ev.Mist > 0f || ev.Chunks > 0)
        {
            var filter = Filter.Pvs(GetCoordinates(ev.Origin), entityMan: EntityManager);
            if (spray.Predictor is { } predictor)
                filter.RemovePlayerByAttachedEntity(predictor);

            RaiseNetworkEvent(ev, filter);
        }

        ProcessPending(now);
    }

    private void ProcessPending(TimeSpan now)
    {
        if (_pending.Count == 0)
            return;

        ClearBlockedCache();
        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            var splat = _pending[i];
            if (splat.Time > now)
                continue;

            _pending[i] = _pending[^1];
            _pending.RemoveAt(_pending.Count - 1);
            PlaceDrop(splat, now);
        }
    }

    private void PlaceDrop(PendingSplat splat, TimeSpan now)
    {
        if (TerminatingOrDeleted(splat.Grid) || !GridQuery.TryComp(splat.Grid, out var grid))
            return;

        if (splat.Face != Vector2i.Zero)
        {
            PlaceWallDrop(splat, grid, now);
            return;
        }

        if (!MapSystem.TryGetTileRef(splat.Grid, grid, splat.Tile, out var tileRef)
            || tileRef.Tile.IsEmpty
            || IsBlocked(splat.Grid, grid, splat.Tile))
            return;

        if (!TryGetSplatter(splat.Grid, grid, splat.Tile, out var splatter))
        {
            if (splat.Solution.Volume <= FixedPoint2.Zero)
                return;

            var uid = Spawn(SplatterPrototype, MapSystem.GridTileToLocal(splat.Grid, grid, splat.Tile));
            if (!_splatterQuery.TryComp(uid, out var spawned))
            {
                Del(uid);
                return;
            }

            splatter = (uid, spawned);
        }

        var comp = splatter.Value.Comp;
        var drop = splat.Drop with
        {
            Color = GetPaletteIndex(comp.Palette, comp.Drops, comp.MaxPalette, splat.Color),
            Time = now,
        };

        comp.NextIndex = AddDrop(comp.Drops, comp.NextIndex, comp.MaxDrops, drop);
        Dirty(splatter.Value);

        var center = MapSystem.GridTileToLocal(splat.Grid, grid, splat.Tile)
            .Offset(new Vector2(drop.X, drop.Y) / 32f);
        _stains.StainAt(center, LandingStainRadius, splat.Solution, LandingStainAmount, splat.Source);

        AddVolume(splatter.Value, splat.Solution);
    }

    private bool TryGetSplatter(
        EntityUid gridUid,
        MapGridComponent grid,
        Vector2i tile,
        [NotNullWhen(true)] out Entity<SplatterComponent>? splatter)
    {
        var anchored = MapSystem.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var ent))
        {
            if (!_splatterQuery.TryComp(ent, out var comp) || TerminatingOrDeleted(ent.Value))
                continue;

            splatter = (ent.Value, comp);
            return true;
        }

        splatter = null;
        return false;
    }

    private static int AddDrop(List<SplatterDrop> drops, int next, int max, SplatterDrop drop)
    {
        if (max <= 0)
            return next;

        if (drops.Count > max)
            drops.RemoveRange(max, drops.Count - max);

        if (drops.Count < max)
            drops.Add(drop);
        else
            drops[next % max] = drop;

        return (next + 1) % max;
    }

    private void AddVolume(Entity<SplatterComponent> ent, Solution solution)
    {
        if (solution.Volume <= FixedPoint2.Zero
            || !_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var solutionEnt, out var current))
            return;

        if (solution.Volume <= current.AvailableVolume)
        {
            _solution.TryAddSolution(solutionEnt.Value, solution);
            return;
        }

        _solution.TryAddSolution(solutionEnt.Value, solution.SplitSolution(current.AvailableVolume));

        var excess = current.Volume - ent.Comp.KeepVolume;
        if (excess > FixedPoint2.Zero)
            solution.AddSolution(_solution.SplitSolution(solutionEnt.Value, excess), _proto);

        _puddle.TrySpillAt(Transform(ent).Coordinates, solution, out _, false);
    }

    private static byte GetPaletteIndex(List<SplatterColor> palette, List<SplatterDrop> drops, int max, SplatterColor color)
    {
        var best = -1;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < palette.Count; i++)
        {
            if (palette[i].Style != color.Style)
                continue;

            var distance = ColorDistance(palette[i].Fresh, color.Fresh);
            if (distance >= bestDistance)
                continue;

            best = i;
            bestDistance = distance;
        }

        if (best >= 0 && bestDistance <= PaletteTolerance)
            return (byte) best;

        if (palette.Count < max)
        {
            palette.Add(color);
            return (byte) (palette.Count - 1);
        }

        for (var i = 0; i < palette.Count; i++)
        {
            if (IsPaletteUsed(drops, i))
                continue;

            palette[i] = color;
            return (byte) i;
        }

        return (byte) Math.Max(best, 0);
    }

    private static bool IsPaletteUsed(List<SplatterDrop> drops, int index)
    {
        foreach (var drop in drops)
        {
            if (drop.Color == index)
                return true;
        }

        return false;
    }

    private static float ColorDistance(Color a, Color b)
    {
        return MathF.Abs(a.R - b.R) + MathF.Abs(a.G - b.G) + MathF.Abs(a.B - b.B) + MathF.Abs(a.A - b.A);
    }
}
