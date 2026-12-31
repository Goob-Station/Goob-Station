using System.Numerics;
using Content.Goobstation.Shared.Splatter;
using Content.Server._Funkystation.WallStains.Systems;
using Content.Shared._Funkystation.WallStains;
using Content.Shared._Funkystation.WallStains.Components;
using Content.Shared.FixedPoint;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

namespace Content.Goobstation.Server.Splatter;

public sealed partial class SplatterSystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private WallStainSystem _wallStains = default!;

    private const float SplashDropsPerUnit = 2f;
    private const int SplashMaxDrops = 7;
    private const float SplashSplatVolume = 0.5f;
    private const float SplashSplatScale = 0.7f;
    private const float SplashSplatScalePerUnit = 0.1f;
    private const float SplashSplatDepth = 0.18f;
    private const float SplashCenter = 0.2f;
    private const float SplashSpread = 0.34f;
    private const float SplashDripChance = 0.35f;
    private const float SplashMinJitter = 0.8f;
    private const float SplashMaxJitter = 1.25f;

    private void PlaceWallDrop(PendingSplat splat, MapGridComponent grid, TimeSpan now)
    {
        if (splat.Solution.Volume <= FixedPoint2.Zero
            || !TryGetWall(splat.Grid, grid, splat.Tile, out var wall))
            return;

        var solution = _wallStains.Rinse(splat.Solution);
        _wallStains.StainWall(wall, solution, splat.Face, 1f, out var stain);
        if (!TryComp<WallSplatterComponent>(stain, out var comp))
            return;

        var color = solution != splat.Solution && _proto.Resolve(StyleFor(solution), out var style)
            ? CreateColor(solution.GetColor(_proto), style)
            : splat.Color;
        comp.Face = splat.Face;
        AddWallDrop(comp, splat.Drop, color, now);
        Dirty(stain, comp);
    }

    [SubscribeLocalEvent]
    private void OnWallSplashed(Entity<WallSplatterComponent> ent, ref WallStainSplashedEvent args)
    {
        var wall = Transform(ent).ParentUid;
        if (!TryComp<WallStainComponent>(ent, out var stain)
            || !TryComp(wall, out TransformComponent? xform)
            || xform.GridUid is not { } gridUid
            || !GridQuery.TryComp(gridUid, out var grid)
            || !_proto.Resolve(StyleFor(args.Solution), out var style))
            return;

        var tile = ToTile(grid, xform.LocalPosition);
        if (!TryGetWall(gridUid, grid, tile, out var surface) || surface != wall)
            return;

        ClearBlockedCache();
        ent.Comp.Face = ResolveFace(gridUid, grid, tile, stain.Direction, -stain.Direction).Face;

        var now = _timing.CurTime;
        var amount = args.Solution.Volume.Float();
        var color = CreateColor(args.Solution.GetColor(_proto), style);
        var count = Math.Clamp((int) MathF.Round(amount * SplashDropsPerUnit), 1, SplashMaxDrops);
        var middle = _random.NextFloat(-SplashCenter, SplashCenter);
        for (var i = 0; i < count; i++)
        {
            var splat = i == 0 && amount >= SplashSplatVolume;
            var shape = splat
                ? SplatterShape.Splat
                : _random.Prob(SplashDripChance) ? SplatterShape.Drip : SplatterShape.Drop;
            var scale = splat ? SplashSplatScale + SplashSplatScalePerUnit * amount : 1f;
            var drop = CreateDrop(grid,
                PickWallOffset(ent.Comp.Face, middle, splat),
                shape,
                (byte) _random.Next(SplatterShapes.Variants(shape)),
                (byte) _random.Next(256),
                (byte) _random.Next(SplatterShapes.MinShade, 256),
                byte.MaxValue,
                SplatterShapes.PackSize(scale * _random.NextFloat(SplashMinJitter, SplashMaxJitter)));
            AddWallDrop(ent.Comp, drop, color, now);
        }

        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnWallWashed(Entity<WallSplatterComponent> ent, ref WallStainWashedEvent args)
    {
        if (!_proto.Resolve(StyleFor(args.Solution), out var style))
            return;

        var now = _timing.CurTime;
        var drops = ent.Comp.Drops;
        ent.Comp.Palette.Clear();
        ent.Comp.Palette.Add(CreateColor(args.Solution.GetColor(_proto), style));
        for (var i = 0; i < drops.Count; i++)
        {
            drops[i] = drops[i] with { Color = 0, Time = now };
        }

        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnWallEvaporated(Entity<WallSplatterComponent> ent, ref WallStainEvaporatedEvent args)
    {
        var comp = ent.Comp;
        var wet = 0;
        foreach (var drop in comp.Drops)
        {
            if (Evaporates(comp, drop))
                wet++;
        }

        var excess = wet - (int) MathF.Ceiling(wet * Math.Clamp(args.Remaining, 0f, 1f));
        if (excess <= 0)
            return;

        for (var i = comp.Drops.Count - 1; i >= 0 && excess > 0; i--)
        {
            if (!Evaporates(comp, comp.Drops[i]))
                continue;

            comp.Drops.RemoveAt(i);
            excess--;
        }

        comp.NextIndex = comp.Drops.Count % Math.Max(1, comp.MaxDrops);
        Dirty(ent);
    }

    private static bool Evaporates(WallSplatterComponent comp, SplatterDrop drop)
    {
        return drop.Color < comp.Palette.Count && comp.Palette[drop.Color].Style == DefaultStyle;
    }

    private static void AddWallDrop(WallSplatterComponent comp, SplatterDrop drop, SplatterColor color, TimeSpan now)
    {
        var placed = drop with
        {
            Color = GetPaletteIndex(comp.Palette, comp.Drops, comp.MaxPalette, color),
            Time = now,
        };
        comp.NextIndex = AddDrop(comp.Drops, comp.NextIndex, comp.MaxDrops, placed);
    }

    private Vector2 PickWallOffset(Vector2i face, float middle, bool splat)
    {
        if (face == Vector2i.Zero)
            return new Vector2(_random.NextFloat(-WallReach, WallReach), _random.NextFloat(-WallReach, WallReach));

        Vector2 outward = face;
        var along = new Vector2(-outward.Y, outward.X);
        var side = splat
            ? middle
            : Math.Clamp(middle + _random.NextFloat(-SplashSpread, SplashSpread), -WallReach, WallReach);
        var depth = splat ? SplashSplatDepth : _random.NextFloat(WallEdge - WallBevel, WallEdge);
        return along * side + outward * depth;
    }
}
