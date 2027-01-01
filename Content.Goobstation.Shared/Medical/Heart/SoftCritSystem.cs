using Content.Goobstation.Common.Medical;
using Content.Shared.ActionBlocker;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;

namespace Content.Goobstation.Shared.Medical.Heart;

public sealed partial class SoftCritSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<SoftCritComponent> ent, ref ComponentStartup args)
    {
        Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<SoftCritComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnRefreshSpeed(Entity<SoftCritComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (_mobState.IsSoftCritical(ent))
            args.ModifySpeed(ent.Comp.SpeedModifier, true);
    }

    private void Refresh(EntityUid uid)
    {
        _blocker.UpdateCanMove(uid);
        _speed.RefreshMovementSpeedModifiers(uid);
    }
}
