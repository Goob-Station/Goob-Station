using Content.Server.Audio;

namespace Content.Server.ParticleAccelerator.EntitySystems;

public sealed partial class ParticleAcceleratorSystem
{
    [Dependency] private readonly AmbientSoundSystem _ambient = default!;
}
