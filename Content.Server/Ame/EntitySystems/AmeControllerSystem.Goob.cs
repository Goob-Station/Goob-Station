using Content.Server.Ame.Components;
using Content.Server.Audio;
using Content.Server.Power.EntitySystems;

namespace Content.Server.Ame.EntitySystems;

public sealed partial class AmeControllerSystem
{
    [Dependency] private readonly AmbientSoundSystem _ambient = default!;

    private void UpdateAmbience(Entity<AmeControllerComponent> ent)
    {
        _ambient.SetAmbience(ent, ent.Comp.Injecting && this.IsPowered(ent, EntityManager));
    }
}
