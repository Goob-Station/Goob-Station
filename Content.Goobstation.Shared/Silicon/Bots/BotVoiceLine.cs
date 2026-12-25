using Robust.Shared.Audio;

namespace Content.Goobstation.Shared.Silicon.Bots;

[DataDefinition]
public sealed partial class BotVoiceLine
{
    [DataField(required: true)]
    public LocId Line;

    [DataField]
    public SoundSpecifier? Sound;
}
