using Content.Goobstation.Shared.Lavaland.Megafauna.Events;
using Content.Goobstation.Shared.Lavaland.Movement;
using Content.Shared.Actions.Components;
using Robust.Shared.Map;
using Robust.Shared.Network;
using System.Numerics;

namespace Content.Goobstation.Shared.Lavaland.Megafauna.Systems;

/// <summary>
/// Handles general actions that are useful for all megafauna bosses.
/// </summary>
public sealed partial class MegafaunaActionsSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private INetManager _net = default!;

    [SubscribeLocalEvent]
    private void OnAttackAction(Entity<ActionsComponent> ent, ref SpawnEntityActionEvent args)
    {
        // PredictedSpawn doesn't support spawning entities without initializing them yet...
        if (_net.IsClient || args.Handled || _xform.GetGrid(args.Target) is null) return;

        EntityUid spawned;
        if (args.Entity is not null && args.AttachToTarget)
        {
            spawned = EntityManager.CreateEntityUninitialized(args.Spawn, new EntityCoordinates(args.Entity.Value, Vector2.Zero));
        }
        else if (args.SpawnAtUser)
        {
            spawned = EntityManager.CreateEntityUninitialized(args.Spawn, Transform(args.Performer).Coordinates);
        }
        else
        {
            spawned = EntityManager.CreateEntityUninitialized(args.Spawn, args.Target);
        }

        var ev = new SpawnedByActionEvent(ent.Owner, args.Entity);
        RaiseLocalEvent(spawned, ref ev);

        // We run MapInitEvent only after SpawnedByActionEvent so all values are already set properly.
        EntityManager.InitializeEntity(spawned);
        EntityManager.RunMapInit(spawned, MetaData(spawned)); // InitializeEntity doesn't trigger MapInit event by itself....

        if (args.Entity is not null && args.AttachToTarget)
        {
            _xform.SetParent(spawned, args.Entity.Value); // It doesn't work without that for whatever reason??
        }

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnTileMovement(Entity<ActionsComponent> ent, ref ToggleTileMovementActionEvent args)
    {
        if (args.Handled) return;

        if (HasComp<HierophantBeatComponent>(args.Target))
        {
            RemComp<HierophantBeatComponent>(args.Target);
        }
        else
        {
            EnsureComp<HierophantBeatComponent>(args.Target);
        }

        args.Handled = true;
    }
}
