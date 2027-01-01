using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Movement.Systems;

namespace Content.Goobstation.Shared.Medical.Injuries;

public sealed partial class ConcussionEffectsSystem : EntitySystem
{
    public const float SevereLevel = 2f;
    private const float SevereSpeedModifier = 0.85f;

    [SubscribeLocalEvent]
    private void OnGetBlur(Entity<ConcussedComponent> ent, ref GetBlurEvent args)
    {
        args.Blur += MathF.Ceiling(ent.Comp.Level);
    }

    [SubscribeLocalEvent]
    private void OnRefreshSpeed(Entity<ConcussedComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.Level >= SevereLevel)
            args.ModifySpeed(SevereSpeedModifier);
    }
}
