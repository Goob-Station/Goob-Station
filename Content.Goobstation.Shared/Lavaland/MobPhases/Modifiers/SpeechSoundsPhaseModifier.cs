using Content.Shared.Speech;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Lavaland.MobPhases.Modifiers;

/// <summary>
/// Changes the sounds the mob makes when it speaks.
/// </summary>
public sealed partial class SpeechSoundsPhaseModifier : MobPhaseModifier
{
    [DataField(required: true)]
    public ProtoId<SpeechSoundsPrototype> SpeechSounds;

    public override void Apply(EntityUid uid, IEntityManager entMan)
    {
        if (!entMan.TryGetComponent(uid, out SpeechComponent? speech)) return;

        speech.SpeechSounds = SpeechSounds;
        entMan.Dirty(uid, speech);
    }
}
