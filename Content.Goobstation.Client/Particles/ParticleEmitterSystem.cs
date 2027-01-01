using Content.Goobstation.Shared.Particles;
using Robust.Client.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Particles;

public sealed partial class ParticleEmitterSystem : EntitySystem
{
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<ParticleEmitterComponent> ent, ref ComponentStartup args)
    {
        if (ent.Comp.HideSprite)
        {
            if (!_particles.Enabled)
                return;

            if (TryComp(ent, out SpriteComponent? sprite))
                _sprite.SetVisible((ent.Owner, sprite), false);
        }

        var coords = _transform.GetMapCoordinates(ent.Owner);
        Spawn(ent, ent.Comp.Effect, coords);
        foreach (var effect in ent.Comp.AdditionalEffects)
        {
            Spawn(ent, effect, coords);
        }
    }

    private void Spawn(
        Entity<ParticleEmitterComponent> ent,
        ProtoId<ParticleEffectPrototype> effect,
        MapCoordinates coords)
    {
        if (_particles.SpawnEffect(effect, coords, ent.Owner, ent.Comp.ColorOverride) is not { } emitter)
            return;

        if (ent.Comp.Intensity != 1f)
            emitter.Intensity = ent.Comp.Intensity;
    }
}
