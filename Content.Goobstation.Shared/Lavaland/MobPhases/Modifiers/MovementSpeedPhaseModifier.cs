using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;

namespace Content.Goobstation.Shared.Lavaland.MobPhases.Modifiers;

/// <summary>
/// Changes the speed of a mob on phase change.
/// </summary>
public sealed partial class MovementSpeedPhaseModifier : MobPhaseModifier
{
    [DataField]
    public float? WalkSpeed;

    [DataField]
    public float? SprintSpeed;

    [DataField]
    public float? Acceleration;

    public override void Apply(EntityUid uid, IEntityManager entMan)
    {
        if (!entMan.TryGetComponent(uid, out MovementSpeedModifierComponent? speed)) return;

        entMan.System<MovementSpeedModifierSystem>().ChangeBaseSpeed(uid, WalkSpeed ?? speed.BaseWalkSpeed, SprintSpeed ?? speed.BaseSprintSpeed, Acceleration ?? speed.Acceleration, speed);
    }
}
