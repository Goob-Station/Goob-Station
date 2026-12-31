using System.Numerics;
using Content.Goobstation.Shared.Particles;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Goobstation.Client.Particles;

public sealed partial class ParticleSystem
{
    public ActiveEmitter? SpawnManualEffect(
        ProtoId<ParticleEffectPrototype> effectId,
        MapCoordinates coords,
        Color? colorOverride = null,
        EntityUid? frame = null)
    {
        if (!_proto.Resolve(effectId, out var proto) || !CanSpawn(proto))
            return null;

        var emitter = CreateEmitter(proto, coords, null);
        emitter.ColorOverride = colorOverride;
        emitter.Exhausted = true;
        SetFrame(emitter, frame);

        _emitters.Add(emitter);
        if (proto.IgnoreQualitySettings)
            _ignoreQualityEmitterCount++;

        return emitter;
    }

    public bool EmitManual(
        ActiveEmitter emitter,
        Vector2 worldPosition,
        Vector2 worldVelocity,
        float height,
        float heightVelocity,
        TimeSpan lifetime,
        float sizeMultiplier = 1f)
    {
        if (!RollQuality(emitter.Proto) || _liveParticleCount >= _globalBudget)
            return false;

        var eyeAngle = (float) _eye.CurrentEye.Rotation;
        var p = EmitParticle(emitter, eyeAngle);
        var velocity = WorldToScreen(worldVelocity, eyeAngle);

        p.Velocity = velocity;
        p.SpawnSpeed = velocity.Length();
        if (emitter.Proto.WorldSpace)
        {
            p.SpawnOrigin = worldPosition;
            p.LocalOffset = Vector2.Zero;
        }
        else
        {
            p.LocalOffset = WorldToScreen(worldPosition - emitter.MapCoords.Position, eyeAngle);
        }

        p.Height = MathF.Max(0f, height);
        p.HeightVelocity = heightVelocity;
        p.Grounded = false;
        p.Lifetime = lifetime > TimeSpan.FromSeconds(MinParticleLifetimeSeconds)
            ? lifetime
            : TimeSpan.FromSeconds(MinParticleLifetimeSeconds);
        p.SizeMultiplier = sizeMultiplier;
        return true;
    }

    public int EmitBurst(ActiveEmitter emitter, int count, Vector2? worldDirection = null, float heightOffset = 0f)
    {
        var eyeAngle = (float) _eye.CurrentEye.Rotation;
        if (worldDirection is { } direction && direction.LengthSquared() > 0.0001f)
        {
            var screen = WorldToScreen(direction, eyeAngle);
            emitter.EffectiveEmitAngle = MathF.Atan2(screen.X, screen.Y);
        }

        var emitted = 0;
        for (var i = 0; i < count; i++)
        {
            if (!RollQuality(emitter.Proto) || _liveParticleCount >= _globalBudget)
                continue;

            var p = EmitParticle(emitter, eyeAngle);
            p.Height = MathF.Max(0f, p.Height + heightOffset);
            emitted++;
        }

        return emitted;
    }

    private bool CanSpawn(ParticleEffectPrototype proto)
    {
        if (_quality != 0)
            return true;

        return proto.IgnoreQualitySettings && _ignoreQualityEmitterCount < MaxIgnoreQualityEmittersAtZero;
    }

    private bool RollQuality(ParticleEffectPrototype proto)
    {
        if (proto.IgnoreQualitySettings)
            return true;

        var mult = QualityMultipliers[Math.Clamp(_quality, 0, QualityMultipliers.Length - 1)];
        return mult >= 1f || _random.Prob(mult);
    }

    private void SetFrame(ActiveEmitter emitter, EntityUid? frame)
    {
        if (frame is not { } frameEnt || Deleted(frameEnt))
            return;

        emitter.Frame = frameEnt;
        emitter.FramePosition = _transform.GetWorldPosition(frameEnt);
    }

    private void UpdateFrame(ActiveEmitter emitter)
    {
        if (emitter.Frame is not { } frame)
            return;

        if (Deleted(frame))
        {
            emitter.Frame = null;
            return;
        }

        var position = _transform.GetWorldPosition(frame);
        var delta = position - emitter.FramePosition;
        emitter.FramePosition = position;

        if (delta == Vector2.Zero || delta.LengthSquared() > TeleportThresholdSquared)
            return;

        if (emitter.AttachedEntity == null)
            emitter.MapCoords = emitter.MapCoords.Offset(delta);

        if (!emitter.Proto.WorldSpace)
            return;

        foreach (var p in emitter.Particles)
        {
            if (p.Alive)
                p.SpawnOrigin += delta;
        }
    }

    private static Vector2 WorldToScreen(Vector2 world, float eyeAngle)
    {
        var cos = MathF.Cos(eyeAngle);
        var sin = MathF.Sin(eyeAngle);
        return new Vector2(world.X * cos - world.Y * sin, world.X * sin + world.Y * cos);
    }
}
