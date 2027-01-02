using System.Numerics;
using Content.Goobstation.Shared.Particles;
using Content.Shared.Movement.Components;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Particles.Visuals;

public sealed partial class JetpackParticlesSystem : EntitySystem
{
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly ProtoId<ParticleEffectPrototype> Effect = "JetpackExhaust";

    private const float MinSpeed = 1f;
    private const float NozzleDistance = 0.25f;
    private const float AimDistance = 10f;

    private readonly Dictionary<EntityUid, ActiveEmitter> _emitters = new();
    private readonly List<EntityUid> _finished = new();

    public override void Initialize()
    {
        base.Initialize();

        UpdatesBefore.Add(typeof(ParticleSystem));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        _finished.Clear();
        foreach (var (uid, emitter) in _emitters)
        {
            if (_particles.Enabled && HasComp<ActiveJetpackComponent>(uid))
                continue;

            emitter.Exhausted = true;
            _finished.Add(uid);
        }

        foreach (var uid in _finished)
        {
            _emitters.Remove(uid);
        }

        if (!_particles.Enabled)
            return;

        var query = EntityQueryEnumerator<ActiveJetpackComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            UpdateJetpack(uid, xform);
        }
    }

    private void UpdateJetpack(EntityUid uid, TransformComponent xform)
    {
        var wearer = _container.TryGetOuterContainer(uid, xform, out var container) ? container.Owner : uid;
        var velocity = TryComp(wearer, out PhysicsComponent? body)
            ? _physics.GetMapLinearVelocity(wearer, body)
            : Vector2.Zero;
        var speed = velocity.Length();
        var moving = speed >= MinSpeed;
        var coords = _transform.GetMapCoordinates(wearer);

        if (!_emitters.TryGetValue(uid, out var emitter))
        {
            if (!moving || _particles.SpawnEffect(Effect, coords) is not { } spawned)
                return;

            _emitters[uid] = emitter = spawned;
        }

        emitter.Intensity = moving ? 1f : 0f;
        if (!moving)
            return;

        var backwards = -velocity / speed;
        emitter.MapCoords = coords.Offset(backwards * NozzleDistance);
        emitter.TargetPosition = coords.Position + backwards * AimDistance;
    }
}
