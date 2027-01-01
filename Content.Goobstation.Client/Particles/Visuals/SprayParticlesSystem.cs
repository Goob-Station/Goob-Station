using System.Numerics;
using Content.Goobstation.Shared.Particles;
using Content.Shared.Physics;
using Content.Shared.Throwing;
using Content.Shared.Vapor;
using Robust.Client.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Particles.Visuals;

public sealed partial class SprayParticlesSystem : EntitySystem
{
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private const float NozzleDistance = 0.35f;
    private const float MaxSprayerDistance = 1.5f;
    private const float MinSpeed = 0.1f;
    private const float MinLength = 0.4f;
    private const float MinReach = 0.3f;
    private const float MinBlockedReach = 0.05f;
    private const float MinFlight = 0.4f;
    private const float MaxFlight = 1.6f;
    private const int WallRays = 7;

    private static readonly TimeSpan MaxStartDelay = TimeSpan.FromSeconds(1);

    private readonly List<EntityUid> _pending = new();
    private readonly List<Jet> _jets = new();

    public override void Initialize()
    {
        base.Initialize();

        UpdatesBefore.Add(typeof(ParticleSystem));
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<SprayParticlesComponent> ent, ref ComponentStartup args)
    {
        if (!_particles.Enabled)
            return;

        if (TryComp(ent, out SpriteComponent? sprite))
            _sprite.SetVisible((ent.Owner, sprite), false);

        _pending.Add(ent);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            if (TryStart(_pending[i]))
                _pending.RemoveAt(i);
        }

        for (var i = _jets.Count - 1; i >= 0; i--)
        {
            if (!UpdateJet(_jets[i], frameTime))
                _jets.RemoveAt(i);
        }
    }

    private bool TryStart(EntityUid uid)
    {
        if (!_particles.Enabled
            || !TryComp(uid, out SprayParticlesComponent? spray)
            || !TryComp(uid, out PhysicsComponent? body))
            return true;

        var speed = body.LinearVelocity.Length();
        if (speed < MinSpeed)
            return false;

        var direction = body.LinearVelocity / speed;
        var coords = _transform.GetMapCoordinates(uid);
        var center = coords.Offset(-direction * NozzleDistance);
        var flight = MinFlight;
        EntityUid? sprayer = null;

        if (TryComp(uid, out ThrownItemComponent? thrown))
        {
            if (thrown.ThrownTime is { } start)
            {
                if (_timing.CurTime - start > MaxStartDelay)
                    return true;

                if (thrown.LandTime is { } land)
                    flight = (float) (land - start).TotalSeconds;
            }

            if (thrown.Thrower is { } thrower && Exists(thrower))
            {
                var position = _transform.GetMapCoordinates(thrower);
                if (position.InRange(coords, MaxSprayerDistance))
                {
                    sprayer = thrower;
                    center = position;
                }
            }
        }

        Color? color = _appearance.TryGetData(uid, VaporVisuals.Color, out Color data) ? data : null;
        if (_particles.SpawnManualEffect(spray.Effect, center, color, Transform(uid).GridUid) is not { } emitter)
            return true;

        emitter.Exhausted = false;
        var length = MathF.Max(speed * flight - NozzleDistance, MinLength);
        _jets.Add(new Jet
        {
            Emitter = emitter,
            Sprayer = sprayer,
            Center = center,
            Direction = direction,
            Length = length,
            Flight = Math.Clamp(flight, MinFlight, MaxFlight),
            Spread = (float) spray.Spread.Theta,
            Count = spray.Count,
            Duration = MathF.Max((float) spray.Duration.TotalSeconds, 0.01f),
            Limits = GetLimits(center, direction, (float) spray.Spread.Theta, length, sprayer),
        });
        return true;
    }

    private bool UpdateJet(Jet jet, float frameTime)
    {
        if (!_particles.Enabled)
        {
            jet.Emitter.Exhausted = true;
            return false;
        }

        if (jet.Sprayer is { } sprayer && Exists(sprayer))
        {
            var position = _transform.GetMapCoordinates(sprayer);
            if (position.InRange(jet.Center, MaxSprayerDistance))
                jet.Center = position;
        }

        jet.Age += frameTime;
        var target = (int) MathF.Ceiling(jet.Count * MathF.Min(jet.Age / jet.Duration, 1f));
        for (; jet.Emitted < target; jet.Emitted++)
        {
            Emit(jet);
        }

        if (jet.Emitted < jet.Count)
            return true;

        jet.Emitter.Exhausted = true;
        return false;
    }

    private void Emit(Jet jet)
    {
        var offset = _random.NextFloat(-0.5f, 0.5f) + _random.NextFloat(-0.5f, 0.5f);
        var direction = new Angle(offset * jet.Spread).RotateVec(jet.Direction);
        var limit = jet.Limits[(int) MathF.Round((offset + 1f) * 0.5f * (WallRays - 1))];

        var drag = MathF.Max(jet.Emitter.Proto.Drag, 0.01f);
        var lifetime = jet.Flight * _random.NextFloat(0.7f, 1f);
        var reach = jet.Length * _random.NextFloat(MinReach, 1f);
        var speed = reach * drag / (1f - MathF.Exp(-drag * lifetime));
        if (reach > limit)
            lifetime = -MathF.Log(1f - limit * drag / speed) / drag;

        var variance = jet.Emitter.Proto.SizeVariance;
        _particles.EmitManual(
            jet.Emitter,
            jet.Center.Position + direction * NozzleDistance,
            direction * speed,
            0f,
            0f,
            TimeSpan.FromSeconds(lifetime),
            1f + _random.NextFloat(-variance, variance));
    }

    private float[] GetLimits(MapCoordinates center, Vector2 direction, float spread, float length, EntityUid? sprayer)
    {
        var limits = new float[WallRays];
        for (var i = 0; i < WallRays; i++)
        {
            var offset = i / (WallRays - 1f) * 2f - 1f;
            var ray = new CollisionRay(
                center.Position,
                new Angle(offset * spread).RotateVec(direction),
                (int) CollisionGroup.Impassable);

            var distance = length + NozzleDistance;
            foreach (var hit in _physics.IntersectRay(center.MapId, ray, distance, sprayer, false))
            {
                distance = MathF.Min(distance, hit.Distance);
            }

            limits[i] = MathF.Max(distance - NozzleDistance, MinBlockedReach);
        }

        return limits;
    }

    private sealed class Jet
    {
        public ActiveEmitter Emitter = default!;
        public EntityUid? Sprayer;
        public MapCoordinates Center;
        public Vector2 Direction;
        public float Length;
        public float Flight;
        public float Spread;
        public float Duration;
        public float Age;
        public int Count;
        public int Emitted;
        public float[] Limits = default!;
    }
}
