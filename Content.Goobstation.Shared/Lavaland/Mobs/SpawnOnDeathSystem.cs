using Content.Shared.EntityTable;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Random.Helpers;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Whitelist;
using Robust.Shared.Timing;

// ReSharper disable EnforceForeachStatementBraces
// ReSharper disable EnforceIfStatementBraces
namespace Content.Goobstation.Shared.Lavaland.Mobs;

public sealed partial class SpawnOnDeathSystem : EntitySystem
{
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnDropAttacked(Entity<SpawnLootOnDeathComponent> ent, ref AttackedEvent args)
    {
        var special = _whitelist.IsWhitelistPassOrNull(ent.Comp.SpecialWeaponWhitelist, args.Used);
        if (ent.Comp.DoSpecialLoot == special) return;

        ent.Comp.DoSpecialLoot = special;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnDropKilled(Entity<SpawnLootOnDeathComponent> ent, ref MobStateChangedEvent args)
    {
        if (!_mobState.IsDead(ent)) return;

        var coords = Transform(ent).Coordinates;

        if (ent.Comp.DeleteOnDeath)
        {
            QueueDel(ent);
        }

        var random = SharedRandomExtensions.PredictedRandom(_timing, GetNetEntity(ent)).GetRandom();
        var droppedSpecial = false;
        if (ent.Comp.DoSpecialLoot && ent.Comp.SpecialTable is not null)
        {
            var specialLoot = _entityTable.GetSpawns(ent.Comp.SpecialTable, random);
            foreach (var item in specialLoot)
            {
                PredictedSpawnAtPosition(item, coords);
            }

            droppedSpecial = true;
        }

        if (ent.Comp.Table is null) return;

        var loot = _entityTable.GetSpawns(ent.Comp.Table, random);
        if (droppedSpecial)
        {
            if (ent.Comp.DropBoth)
            {
                foreach (var item in loot)
                {
                    PredictedSpawnAtPosition(item, coords);
                }
            }
        }
        else
        {
            foreach (var item in loot)
            {
                PredictedSpawnAtPosition(item, coords);
            }
        }
    }
}
