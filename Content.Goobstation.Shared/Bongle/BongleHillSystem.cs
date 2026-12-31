using Content.Shared.Chat;
using Content.Shared.Destructible;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Content.Shared.Random.Helpers;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Bongle;

public sealed partial class BongleHillSystem : EntitySystem
{
    [Dependency] private BongleSystem _bongle = default!;
    [Dependency] private SharedChatSystem _chat = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TurfSystem _turf = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<BongleHillComponent> ent, ref ComponentStartup args)
    {
        ent.Comp.Container = _container.EnsureContainer<Container>(ent.Owner, ent.Comp.ContainerId);
    }

    [SubscribeLocalEvent]
    private void OnStepTriggerAttempt(Entity<BongleHillComponent> ent, ref StepTriggerAttemptEvent args)
    {
        args.Continue = true;
    }

    [SubscribeLocalEvent]
    private void OnStepTriggered(Entity<BongleHillComponent> ent, ref StepTriggeredOffEvent args)
    {
        if (!_net.IsServer)
            return;

        var tripper = args.Tripper;

        if (ent.Comp.IncapacitatedOnly && HasComp<MobStateComponent>(tripper) && !_mob.IsIncapacitated(tripper))
            return;

        if (!_container.Insert(tripper, ent.Comp.Container))
            return;

        ent.Comp.Points += GetPoints(ent.Comp, tripper);
        _audio.PlayPvs(ent.Comp.SuckedInSound, ent);

        if (_mob.IsDead(tripper) && _whitelist.IsWhitelistPass(ent.Comp.TriumphWhitelist, tripper) && !_whitelist.IsWhitelistPass(ent.Comp.TriumphBlacklist, tripper))
        {
            ent.Comp.BingleCorpses++;

            if (ent.Comp.BingleCorpses >= ent.Comp.CorpsesForTriumph)
            {
                ent.Comp.BingleCorpses -= ent.Comp.CorpsesForTriumph;
                _bongle.BoostBongles(ent.Comp.CapacityIncrease, ent.Comp.SpitIncrease);
            }
        }

        if (ent.Comp.Points < ent.Comp.PointsToSpread)
            return;

        if (!TrySpread(ent))
            return;

        ent.Comp.Points -= ent.Comp.PointsToSpread;
    }

    [SubscribeLocalEvent]
    private void OnDestruction(Entity<BongleHillComponent> ent, ref DestructionEventArgs args)
    {
        _container.EmptyContainer(ent.Comp.Container);
    }

    private bool TrySpread(Entity<BongleHillComponent> ent)
    {
        var freeSpots = GetFreePositionsNearby(ent.Owner, ent.Comp.SpreadMinRange, ent.Comp.SpreadMaxRange);
        if (freeSpots.Count == 0)
        {
            return false;
        }

        var rand = SharedRandomExtensions.PredictedRandom(_timing, GetNetEntity(ent.Owner));
        var coords = freeSpots[rand.Next(freeSpots.Count)];

        var hillCount = 0;
        var ascended = false;
        var query = EntityQueryEnumerator<BongleHillComponent>();
        while (query.MoveNext(out _, out var hill))
        {
            hillCount++;
            ascended |= hill.Ascended;
        }

        _bongle.UpgradeBongles();

        if (!ascended && hillCount >= ent.Comp.AscensionHillCount)
        {
            _bongle.AscendBongles();
            _chat.DispatchGlobalAnnouncement(Loc.GetString("heretic-ascension-bongle"), Name(ent.Owner), true, ent.Comp.AscensionSound, ent.Comp.AnnouncementColor);

            var hills = EntityQueryEnumerator<BongleHillComponent>();
            while (hills.MoveNext(out _, out var ascendedHill))
            {
                ascendedHill.Ascended = true;
            }
        }

        SpawnAtPosition(ent.Comp.HillProto, coords);
        SpawnAtPosition(ent.Comp.BongleProto, coords);
        return true;
    }

    // Unobstructed tile check
    private List<EntityCoordinates> GetFreePositionsNearby(EntityUid uid, float minRange, float maxRange)
    {
        var freeSpots = new List<EntityCoordinates>();
        var xform = Transform(uid);

        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
        {
            return freeSpots;
        }

        var origin = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        var range = (int) MathF.Ceiling(maxRange);
        var minSquared = minRange * minRange;
        var maxSquared = maxRange * maxRange;

        for (var x = -range; x <= range; x++)
        {
            for (var y = -range; y <= range; y++)
            {
                var distanceSquared = x * x + y * y;
                if (distanceSquared < minSquared || distanceSquared > maxSquared)
                    continue;

                var tile = origin + new Vector2i(x, y);

                if (!_map.TryGetTileRef(gridUid, grid, tile, out var tileRef) || tileRef.Tile.IsEmpty)
                    continue;

                if (_turf.IsTileBlocked(gridUid, tile, CollisionGroup.Impassable, grid))
                    continue;

                freeSpots.Add(_map.GridTileToLocal(gridUid, grid, tile));
            }
        }

        return freeSpots;
    }

    private int GetPoints(BongleHillComponent comp, EntityUid target)
    {
        if (comp.PointValues is not null)
        {
            foreach (var value in comp.PointValues)
            {
                if (_whitelist.IsWhitelistPass(value.Whitelist, target))
                    return value.Points;
            }
        }

        return comp.DefaultPoints;
    }
}
