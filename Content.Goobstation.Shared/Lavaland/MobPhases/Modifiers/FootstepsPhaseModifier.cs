using Content.Shared.Movement.Components;
using Robust.Shared.Audio;

namespace Content.Goobstation.Shared.Lavaland.MobPhases.Modifiers;

/// <summary>
/// Changes the footstep sounds of a mob. They must already have a FootstepModifier for this to work.
/// </summary>
public sealed partial class FootstepsPhaseModifier : MobPhaseModifier
{
    [DataField(required: true)]
    public SoundSpecifier Sound;

    public override void Apply(EntityUid uid, IEntityManager entMan)
    {
        if (!entMan.TryGetComponent(uid, out FootstepModifierComponent? footsteps)) return;

        footsteps.FootstepSoundCollection = Sound;
        entMan.Dirty(uid, footsteps);
    }
}
