using System.Numerics;
using Content.Goobstation.Client.Particles;
using Content.Goobstation.Shared.Particles;
using Content.Goobstation.Shared.Splatter;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Goobstation.Client.Splatter;

public sealed partial class SplatterSpraySystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const float MinFlightTime = 0.04f;
    private const float LifetimePadding = 0.3f;
    private const float MaxSourceDriftSquared = 4f;
    private const int RadialMistBursts = 6;

    private readonly Dictionary<(ProtoId<ParticleEffectPrototype>, Color), ActiveEmitter?> _emitters = new();

    [SubscribeNetworkEvent]
    private void OnSpray(SplatterSprayEvent ev)
    {
        Play(ev);
    }

    public void Play(SplatterSprayEvent ev)
    {
        if (!_proto.Resolve(ev.Style, out var style))
            return;

        var origin = GetCoordinates(ev.Origin);
        if (!origin.IsValid(EntityManager))
            return;

        var originMap = _transform.ToMapCoordinates(origin);
        if (originMap.MapId == MapId.Nullspace)
            return;

        var frame = origin.EntityId;
        var rotation = _transform.GetWorldRotation(frame);
        var sourcePosition = originMap.Position;
        if (TryGetEntity(ev.Source, out var source) && !TerminatingOrDeleted(source.Value))
        {
            var sourceMap = _transform.GetMapCoordinates(source.Value);
            if (sourceMap.MapId == originMap.MapId
                && (sourceMap.Position - sourcePosition).LengthSquared() < MaxSourceDriftSquared)
                sourcePosition = sourceMap.Position;
        }

        _emitters.Clear();

        foreach (var flight in ev.Flights)
        {
            if (style.Droplets.Count == 0)
                break;

            var droplet = style.Droplets[Math.Min(flight.Size, style.Droplets.Count - 1)];
            if (GetEmitter(droplet, originMap, PickColor(style, ev.Color), frame) is not { } emitter)
                continue;

            var start = sourcePosition + rotation.RotateVec(flight.Start);
            var target = sourcePosition + rotation.RotateVec(flight.Target);
            var time = MathF.Max(flight.Time, MinFlightTime);
            var gravity = emitter.Proto.HeightGravity;
            var velocity = (target - start) / time;
            var heightVelocity = (gravity * time * time * 0.5f - flight.Height) / time;

            _particles.EmitManual(emitter,
                start,
                velocity,
                flight.Height,
                heightVelocity,
                TimeSpan.FromSeconds(time + LifetimePadding));
        }

        var emitPosition = sourcePosition + rotation.RotateVec(ev.EmitOffset);
        var direction = rotation.RotateVec(ev.Direction);
        SpawnMist(style, ev, new MapCoordinates(emitPosition + ScreenUp() * ev.EmitHeight, originMap.MapId), direction, frame);
        SpawnChunks(style, ev, new MapCoordinates(emitPosition, originMap.MapId), direction, frame);

        _emitters.Clear();
    }

    private void SpawnMist(SplatterStylePrototype style, SplatterSprayEvent ev, MapCoordinates coords, Vector2 direction, EntityUid frame)
    {
        if (ev.Mist <= 0f || style.Mist is not { } mist)
            return;

        var count = (int) MathF.Round(style.MistCount * ev.Mist);
        if (count <= 0 || GetEmitter(mist, coords, ev.Color, frame) is not { } emitter)
            return;

        if (direction.LengthSquared() > 0.0001f)
        {
            _particles.EmitBurst(emitter, count, direction);
            return;
        }

        var perBurst = Math.Max(1, count / RadialMistBursts);
        for (var i = 0; i < RadialMistBursts; i++)
        {
            _particles.EmitBurst(emitter, perBurst, new Angle(MathF.Tau * i / RadialMistBursts).ToVec());
        }
    }

    private void SpawnChunks(SplatterStylePrototype style, SplatterSprayEvent ev, MapCoordinates coords, Vector2 direction, EntityUid frame)
    {
        if (ev.Chunks == 0 || style.Chunks.Count == 0)
            return;

        var radial = direction.LengthSquared() < 0.0001f;
        for (var i = 0; i < ev.Chunks; i++)
        {
            if (GetEmitter(_random.Pick(style.Chunks), coords, PickColor(style, ev.Color), frame) is not { } emitter)
                continue;

            var chunkDirection = radial ? _random.NextAngle().ToVec() : direction;
            _particles.EmitBurst(emitter, 1, chunkDirection, ev.EmitHeight);
        }
    }

    private ActiveEmitter? GetEmitter(ProtoId<ParticleEffectPrototype> id, MapCoordinates coords, Color color, EntityUid frame)
    {
        if (_emitters.TryGetValue((id, color), out var existing))
            return existing;

        var emitter = _particles.SpawnManualEffect(id, coords, color, frame);
        _emitters[(id, color)] = emitter;
        return emitter;
    }

    private Color PickColor(SplatterStylePrototype style, Color baseColor)
    {
        if (style.Speckles.Count == 0 || !_random.Prob(Math.Clamp(style.ParticleSpeckleChance, 0f, 1f)))
            return baseColor;

        var total = 0f;
        foreach (var speckle in style.Speckles)
        {
            total += speckle.Weight;
        }

        var roll = _random.NextFloat(total);
        foreach (var speckle in style.Speckles)
        {
            roll -= speckle.Weight;
            if (roll <= 0f)
                return speckle.Color.WithAlpha(baseColor.A);
        }

        return baseColor;
    }

    private Vector2 ScreenUp()
    {
        var angle = (float) _eye.CurrentEye.Rotation;
        return new Vector2(MathF.Sin(angle), MathF.Cos(angle));
    }
}
