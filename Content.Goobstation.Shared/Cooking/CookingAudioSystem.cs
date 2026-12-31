using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class CookingAudioSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    public void PlayReplacing(ref EntityUid? stream, SoundSpecifier? sound, EntityUid source, EntityUid? user = null)
    {
        if (_net.IsClient && !_timing.IsFirstTimePredicted)
            return;

        _audio.Stop(stream);
        stream = _audio.PlayPredicted(sound, source, user)?.Entity;
    }
}
