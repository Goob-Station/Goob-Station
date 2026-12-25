using System.Numerics;
using Content.Goobstation.Client.Particles;
using Content.Goobstation.Shared.Projectiles.ImpactMarks;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Goobstation.Client.Projectiles.ImpactMarks;

public sealed partial class ImpactMarksVisualsSystem : EntitySystem
{
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private const float SurfaceOffset = 0.03f;

    private static readonly string[] DentStates = { "impact1", "impact2", "impact3" };

    private readonly List<string> _layerKeys = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeAllEvent<ImpactDebrisEvent>(OnImpactDebris);
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<BulletHolesComponent> ent, ref ComponentStartup args)
    {
        UpdateHoles(ent);
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<BulletHolesComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateHoles(ent);
    }

    private void UpdateHoles(Entity<BulletHolesComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var spriteEnt = (ent.Owner, sprite);
        var holes = ent.Comp.Holes;
        for (var i = 0; i < holes.Count; i++)
        {
            var hole = holes[i];
            var key = GetLayerKey(i);
            var state = hole.Type switch
            {
                BulletHoleType.Scorch => "scorch",
                BulletHoleType.Dent => DentStates[hole.Variant % DentStates.Length],
                _ => "bullet_hole",
            };

            if (!_sprite.LayerMapTryGet(spriteEnt, key, out var index, false))
            {
                index = _sprite.AddLayer(spriteEnt, new SpriteSpecifier.Rsi(ent.Comp.Sprite, state));
                _sprite.LayerMapSet(spriteEnt, key, index);
            }
            else
            {
                _sprite.LayerSetRsi(spriteEnt, index, ent.Comp.Sprite, state);
            }

            _sprite.LayerSetOffset(spriteEnt, index, hole.Offset);
            _sprite.LayerSetRotation(spriteEnt, index, hole.Rotation);
        }

        for (var i = holes.Count; i < _layerKeys.Count; i++)
        {
            _sprite.RemoveLayer(spriteEnt, _layerKeys[i], false);
        }
    }

    private string GetLayerKey(int index)
    {
        while (_layerKeys.Count <= index)
        {
            _layerKeys.Add($"bullet-hole-{_layerKeys.Count}");
        }

        return _layerKeys[index];
    }

    private void OnImpactDebris(ImpactDebrisEvent ev)
    {
        var target = GetEntity(ev.Target);
        if (!TryComp<ImpactDebrisComponent>(target, out var comp))
            return;

        var normal = ev.Normal;
        var dir = ev.Direction;
        var origin = ev.Coordinates.Offset(normal * SurfaceOffset);

        if (comp.Smoke is { } smoke)
        {
            var smokeDir = Vector2.Normalize(normal * 2f - dir);
            _particles.SpawnEffectAimAt(smoke, origin, origin.Position + smokeDir);
        }

        if (ev.Debris && comp.Debris is { } debris)
        {
            var reflected = dir - 2f * Vector2.Dot(dir, normal) * normal;
            var debrisDir = Vector2.Normalize(reflected + normal * 0.6f);
            _particles.SpawnEffectAimAt(debris, origin, origin.Position + debrisDir);
        }
    }
}
