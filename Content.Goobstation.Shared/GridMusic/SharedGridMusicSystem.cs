using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.GridMusic;

/// <summary>
/// Detects when a player changes grid. The actual music playing is client stuff.
/// </summary>
public abstract partial class SharedGridMusicSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnParentChanged(ref EntParentChangedMessage args)
    {
        if (!_timing.IsFirstTimePredicted) return;

        if (!TryComp(args.Entity, out ActorComponent? actor)) return;

        EntityUid? oldGrid = null;
        if (args.OldParent is not null && TryComp(args.OldParent.Value, out TransformComponent? oldXform))
        {
            oldGrid = oldXform.GridUid;
        }

        var newGrid = args.Transform.GridUid;
        if (oldGrid == newGrid) return;

        OnGridChanged((args.Entity, actor), oldGrid, newGrid);
    }

    protected virtual void OnGridChanged(Entity<ActorComponent> ent, EntityUid? oldGrid, EntityUid? newGrid) { }
}
