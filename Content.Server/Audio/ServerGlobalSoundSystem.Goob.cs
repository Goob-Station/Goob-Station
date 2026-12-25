using Content.Shared.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Player;

namespace Content.Server.Audio;

public sealed partial class ServerGlobalSoundSystem
{
    public void DispatchEventMusic(Filter filter, SoundSpecifier sound, StationEventMusicType type, AudioParams? audioParams = null)
    {
        var msg = new StationEventMusicEvent(_audio.ResolveSound(sound), type, audioParams ?? sound.Params);
        RaiseNetworkEvent(msg, filter);
    }
}
