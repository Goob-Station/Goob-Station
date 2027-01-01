using System.Numerics;
using Content.Goobstation.Shared.Atmos;
using Content.Goobstation.Shared.Particles;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Particles.Visuals;

public sealed partial class BreathFogSystem : EntitySystem
{
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SpriteAnchorSystem _anchor = default!;

    private static readonly ProtoId<ParticleEffectPrototype> Effect = "BreathFog";

    private static readonly Vector2 Mouth = new(0f, 0.2f);
    private const float MouthDistance = 0.13f;
    private const float AimDistance = 2f;

    [SubscribeNetworkEvent]
    private void OnBreathFog(BreathFogEvent args)
    {
        if (!TryGetEntity(args.Breather, out var uid)
            || !TryComp(uid, out SpriteComponent? sprite)
            || !sprite.Visible
            || _container.IsEntityOrParentInContainer(uid.Value))
            return;

        var ent = new Entity<SpriteComponent>(uid.Value, sprite);
        var facing = _anchor.GetFacing(ent);
        var forward = facing.ToVec();
        var side = new Vector2(forward.X, MathF.Max(forward.Y, 0f)) * MouthDistance;
        var coords = _anchor.GetPosition(ent, Mouth + side, facing);
        if (coords.MapId == MapId.Nullspace)
            return;

        var target = _anchor.GetPosition(ent, Mouth + side + forward * AimDistance, facing);
        if (_particles.SpawnEffectAimAt(Effect, coords, target.Position) is { } emitter)
            _particles.SetFrame(emitter, Transform(uid.Value).GridUid);
    }
}
