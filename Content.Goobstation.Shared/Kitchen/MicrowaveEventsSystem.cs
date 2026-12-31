using Content.Shared.Kitchen.Components;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Kitchen;

public sealed partial class MicrowaveEventsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnRemoveAttempt(Entity<ActiveMicrowaveComponent> ent, ref ContainerIsRemovingAttemptEvent args)
    {
        if (ent.Comp.CookTimeEnd > _timing.CurTime)
            args.Cancel();
    }
}
