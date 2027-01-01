using Content.Server.Audio;

namespace Content.Server.Cloning;

public sealed partial class CloningPodSystem
{
    [Dependency] private readonly AmbientSoundSystem _ambient = default!;
}
