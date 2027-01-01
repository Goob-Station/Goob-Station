using Content.Goobstation.Shared.Spawner;
using Content.Shared.Damage.Systems;
using Content.Shared.EntityTable;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared.Random.Helpers;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.Spawners;

/// <summary>
/// Waits for player to get near before spawning mobs.
/// Can spawn different mobs based on thresholds.
/// Continues to spawn mobs once triggered until it can no longer do so.
/// </summary>
public sealed partial class MobSpawnerNodeSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private VicinitySpawnerSystem _vicinity = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MobSpawnerNodeComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.Active)
            {
                TryProximityActivate((uid, comp));
                continue;
            }

            if (_timing.CurTime < comp.NextSpawn) continue;

            if (comp.MaxSpawns is { } max && comp.SpawnCount >= max) continue;

            comp.NextSpawn = _timing.CurTime + comp.SpawnInterval;
            comp.SpawnCount++;
            Dirty(uid, comp);

            SpawnMobs((uid, comp), comp.MobsPerSpawn);
        }
    }

    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<MobSpawnerNodeComponent> ent, ref DamageChangedEvent args)
    {
        if (_timing.ApplyingState || !args.DamageIncreased) return;

        if (!ent.Comp.Hurt)
        {
            ent.Comp.Hurt = true;
            Dirty(ent);

            _audio.PlayPredicted(ent.Comp.HurtSound, ent.Owner, null);
        }

        if (!ent.Comp.Active)
        {
            Activate(ent);
        }

        AdvanceStages(ent, args.Damageable.TotalDamage);
    }

    private void TryProximityActivate(Entity<MobSpawnerNodeComponent> ent)
    {
        // Someone really oughta make ActorComponent shared.
        if (_net.IsClient || _timing.CurTime < ent.Comp.NextCheck) return;

        ent.Comp.NextCheck = _timing.CurTime + ent.Comp.CheckInterval;

        if (!IsPlayerNearby(ent)) return;

        _audio.PlayPredicted(ent.Comp.ActivateSound, ent.Owner, null);
        Activate(ent);
    }

    private bool IsPlayerNearby(Entity<MobSpawnerNodeComponent> ent)
    {
        var players = _lookup.GetEntitiesInRange<ActorComponent>(Transform(ent.Owner).Coordinates, ent.Comp.ActivationRange);

        foreach (var player in players)
        {
            if (_mobState.IsAlive(player.Owner))
            {
                return true;
            }
        }

        return false;
    }

    private void Activate(Entity<MobSpawnerNodeComponent> ent)
    {
        ent.Comp.Active = true;
        ent.Comp.NextSpawn = _timing.CurTime + ent.Comp.ActivationDelay;
        Dirty(ent);
    }

    private void AdvanceStages(Entity<MobSpawnerNodeComponent> ent, FixedPoint2 damage)
    {
        var waveSize = 0;

        // I don't think we need healing to revert stages because that can lead to some issues.
        while (ent.Comp.Stage < ent.Comp.Stages.Count && damage >= ent.Comp.Stages[ent.Comp.Stage].Damage)
        {
            var stage = ent.Comp.Stages[ent.Comp.Stage];
            waveSize += stage.WaveSize;
            _audio.PlayPredicted(stage.Sound, ent.Owner, null);

            ent.Comp.Stage++;
            Dirty(ent);
        }

        SpawnMobs(ent, waveSize);
    }

    private EntityTableSelector GetCurrentTable(Entity<MobSpawnerNodeComponent> ent)
    {
        var table = ent.Comp.Table;

        for (var i = 0; i < ent.Comp.Stage; i++)
        {
            table = ent.Comp.Stages[i].Table ?? table;
        }

        return table;
    }

    private void SpawnMobs(Entity<MobSpawnerNodeComponent> ent, int amount)
    {
        if (amount <= 0) return;

        var table = GetCurrentTable(ent);
        var center = Transform(ent.Owner).Coordinates;
        var freeSpots = _vicinity.GetFreePositionsNearby(ent.Owner, ent.Comp.SpawnRange);
        var rand = SharedRandomExtensions.PredictedRandom(_timing, GetNetEntity(ent.Owner));

        // Obstruction check
        for (var i = 0; i < amount; i++)
        {
            var coords = center;
            if (freeSpots.Count > 0)
            {
                var index = rand.Next(freeSpots.Count);
                coords = freeSpots[index];
                freeSpots.RemoveSwap(index);
            }

            foreach (var proto in _entityTable.GetSpawns(table, rand.GetRandom()))
            {
                PredictedSpawnAtPosition(proto, coords);
            }
        }
    }
}
