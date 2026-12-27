using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;

namespace Content.Goobstation.Server.Contamination;

public sealed partial class ContaminationSystem
{
    private static readonly TimeSpan WashedDuration = TimeSpan.FromSeconds(20);

    [SubscribeLocalEvent]
    private void OnWashedHandsContact(Entity<WashedHandsComponent> ent, ref ContactInteractionEvent args)
    {
        if (GetGloves(ent) == null && HasComp<MobStateComponent>(args.Other))
            RemCompDeferred<WashedHandsComponent>(ent);
    }

    private void SetHandsWashed(EntityUid mob, float fraction)
    {
        if (fraction < 1f || GetGloves(mob) != null)
            return;

        EnsureComp<WashedHandsComponent>(mob).ExpiresAt = _timing.CurTime + WashedDuration;
    }

    private bool HasWashedHands(EntityUid mob)
    {
        return TryComp<WashedHandsComponent>(mob, out var washed) && washed.ExpiresAt > _timing.CurTime;
    }

    private float GetContactHandGerms(EntityUid mob)
    {
        if (GetGloves(mob) == null && HasWashedHands(mob))
            return 0f;

        return GetHandGerms(mob);
    }
}
