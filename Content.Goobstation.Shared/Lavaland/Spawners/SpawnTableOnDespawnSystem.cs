using Content.Shared.EntityTable;
using Content.Shared.Random.Helpers;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Lavaland.Spawners;

public sealed partial class SpawnTableOnDespawnSystem : EntitySystem
{
    [Dependency] private EntityTableSystem _table = default!;
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnDespawn(Entity<SpawnTableOnDespawnComponent> ent, ref TimedDespawnEvent args)
    {
        if (!TryComp(ent, out TransformComponent? xform)) return;

        var random = SharedRandomExtensions.PredictedRandom(_timing, GetNetEntity(ent)).GetRandom();
        var picked = _table.GetSpawns(ent.Comp.Table, random);
        foreach (var pick in picked)
        {
            PredictedSpawnAtPosition(pick, xform.Coordinates);
        }
    }
}
