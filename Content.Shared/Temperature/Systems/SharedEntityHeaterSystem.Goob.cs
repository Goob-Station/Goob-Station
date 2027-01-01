using Content.Shared.Audio;

namespace Content.Shared.Temperature.Systems;

public abstract partial class SharedEntityHeaterSystem
{
    [Dependency] private readonly SharedAmbientSoundSystem _ambient = default!;
}
