using Content.Shared._Shitmed.DoAfter;
using Content.Shared.StatusEffectNew.Components;

namespace Content.Shared.StatusEffectNew;

public sealed partial class StatusEffectsSystem
{
    [SubscribeLocalEvent]
    private void OnGoobDoAfterDelay(Entity<StatusEffectContainerComponent> ent, ref GetDoAfterDelayMultiplierEvent args)
    {
        RelayEvent(ent, args);
    }
}
