// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._Starlight.VentCrawling;
using Content.Server.Antag;
using Content.Server.Pinpointer;
using Content.Server.StationEvents.Components;
using Content.Shared._Starlight.VentCrawling;
using Content.Shared.Coordinates;
using Content.Shared.EntityTable;
using Content.Shared.GameTicking.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.StationEvents.Events;

/// <summary>
/// based off of VentCrittersRule. spawns critters inside vent
/// </summary>
public sealed partial class VentCrawlerSpawnRuleSystem : StationEventSystem<VentCrawlerSpawnRuleComponent>
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private VentCrawlerTubeSystem _ventCrawl = default!;

    protected override void Added(EntityUid uid, VentCrawlerSpawnRuleComponent comp, GameRuleComponent gameRule, GameRuleAddedEvent args)
    {
        PickLocation(comp);
        if (comp.Location is not { } vent)
        {
            ForceEndSelf(uid, gameRule);
            return;
        }

        var mapCoords = _transform.ToMapCoordinates(vent.ToCoordinates());
        if (!_navMap.TryGetNearestBeacon(mapCoords, out var beacon, out _))
            return;

        var nearest = beacon?.Comp?.Text!;
        Comp<StationEventComponent>(uid).StartAnnouncement = Loc.GetString("station-event-vent-creatures-start-announcement-deltav", ("location", nearest));

        base.Added(uid, comp, gameRule, args);
    }

    protected override void Ended(EntityUid uid, VentCrawlerSpawnRuleComponent comp, GameRuleComponent gameRule, GameRuleEndedEvent args)
    {
        base.Ended(uid, comp, gameRule, args);

        if (comp.Location is not { } vent)
            return;

        var players = _antag.GetTotalPlayerCount(_player.Sessions);
        var min = comp.Min * players / comp.PlayerRatio;
        var max = Math.Max(comp.Max * players / comp.PlayerRatio, min);
        var count = Math.Max(RobustRandom.Next(min, max), 1);
        Log.Info($"Spawning {count} vent crawler critters for {ToPrettyString(uid):rule}");
        for (int i = 0; i < count; i++)
        {
            foreach (var spawn in _entityTable.GetSpawns(comp.Table))
            {
                var s = _ventCrawl.TryInsert(
                    vent,
                    SpawnAtPosition(spawn, vent.ToCoordinates())
                );
            }
        }

        if (comp.SpecialEntries.Count == 0)
            return;

        // guaranteed spawn
        var specialEntry = RobustRandom.Pick(comp.SpecialEntries);
        _ventCrawl.TryInsert(
            vent,
            SpawnAtPosition(specialEntry.PrototypeId, vent.ToCoordinates())
        );
    }

    private void PickLocation(VentCrawlerSpawnRuleComponent comp)
    {
        if (!TryGetRandomStation(out var station))
            return;

        var locations = EntityQueryEnumerator<VentCritterSpawnLocationComponent, TransformComponent>();
        var validLocations = new List<EntityUid>();
        while (locations.MoveNext(out var uid, out _, out var transform))
        {
            if (CompOrNull<StationMemberComponent>(transform.GridUid)?.Station == station)
            {
                validLocations.Add(uid);
            }
        }

        if (validLocations.Count > 0)
            comp.Location = RobustRandom.Pick(validLocations);
    }
}