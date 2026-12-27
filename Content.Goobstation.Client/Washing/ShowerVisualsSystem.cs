using System.Numerics;
using Content.Goobstation.Client.Particles;
using Content.Goobstation.Shared.Particles;
using Content.Goobstation.Shared.Washing;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Washing;

public sealed partial class ShowerVisualsSystem : EntitySystem
{
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IEyeManager _eye = default!;

    private static readonly ProtoId<ParticleEffectPrototype> Steam = "ShowerSteam";
    private static readonly ProtoId<ParticleEffectPrototype> Droplets = "ShowerDroplets";
    private static readonly ProtoId<ParticleEffectPrototype> DropletsLow = "ShowerDropletsLow";

    private const float SideSpeed = 0.7f;
    private const double RotationTolerance = 0.001;

    private readonly Dictionary<EntityUid, ShowerEmitters> _emitters = new();

    private sealed class ShowerEmitters
    {
        public ActiveEmitter? Steam;
        public ActiveEmitter? Droplets;
        public Direction Direction;
        public Angle World;
        public Angle Eye;
    }

    private readonly record struct HeadLayout(
        ProtoId<ParticleEffectPrototype> Effect,
        Vector2 Ground,
        Vector2 SteamOffset,
        float Speed,
        Angle EmitAngle);

    [SubscribeLocalEvent]
    private void OnStartup(Entity<ShowerComponent> ent, ref ComponentStartup args)
    {
        UpdateEmitters(ent);
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<ShowerComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateEmitters(ent);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<ShowerComponent> ent, ref ComponentShutdown args)
    {
        Stop(ent);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_emitters.Count == 0)
            return;

        var eye = _eye.CurrentEye.Rotation;
        foreach (var (uid, emitters) in _emitters)
        {
            if (TerminatingOrDeleted(uid))
                continue;

            var world = _transform.GetWorldRotation(uid);
            if (Math.Abs((world - emitters.World).Theta) < RotationTolerance
                && Math.Abs((eye - emitters.Eye).Theta) < RotationTolerance)
                continue;

            if (ScreenDirection(world, eye) != emitters.Direction)
            {
                _particles.RemoveParticle(emitters.Droplets);
                emitters.Droplets = null;
            }

            Place(uid, emitters, world, eye);
        }
    }

    private void UpdateEmitters(Entity<ShowerComponent> ent)
    {
        if (!ent.Comp.Enabled)
        {
            Stop(ent);
            return;
        }

        if (_emitters.ContainsKey(ent))
            return;

        var emitters = new ShowerEmitters();
        _emitters[ent] = emitters;
        Place(ent, emitters, _transform.GetWorldRotation(ent), _eye.CurrentEye.Rotation);
    }

    private void Place(EntityUid uid, ShowerEmitters emitters, Angle world, Angle eye)
    {
        emitters.World = world;
        emitters.Eye = eye;
        emitters.Direction = ScreenDirection(world, eye);

        var layout = Layout(emitters.Direction);
        var origin = _transform.GetMapCoordinates(uid);
        var droplets = Offset(origin, eye, layout.Ground);
        var steam = Offset(origin, eye, layout.SteamOffset);

        if (emitters.Droplets == null)
        {
            emitters.Droplets = _particles.SpawnEffect(layout.Effect, droplets);
            if (emitters.Droplets != null && layout.Speed > 0f)
            {
                ParticleSystem.UpdateRuntime(emitters.Droplets, new ParticleRuntimeOverrides
                {
                    Speed = layout.Speed,
                    EmitAngle = layout.EmitAngle,
                });
            }
        }
        else
        {
            emitters.Droplets.MapCoords = droplets;
        }

        if (emitters.Steam == null)
            emitters.Steam = _particles.SpawnEffect(Steam, steam);
        else
            emitters.Steam.MapCoords = steam;
    }

    private static Direction ScreenDirection(Angle world, Angle eye)
    {
        return (world + eye).GetCardinalDir();
    }

    private static MapCoordinates Offset(MapCoordinates origin, Angle eye, Vector2 screen)
    {
        return origin.Offset((-eye).RotateVec(screen));
    }

    private static HeadLayout Layout(Direction direction)
    {
        return direction switch
        {
            Direction.North => new HeadLayout(DropletsLow, new Vector2(0f, -0.47f), new Vector2(0f, -0.3f), 0f, Angle.Zero),
            Direction.East => new HeadLayout(Droplets, new Vector2(-0.3f, -0.47f), new Vector2(-0.05f, -0.3f), SideSpeed, Angle.FromDegrees(90)),
            Direction.West => new HeadLayout(Droplets, new Vector2(0.3f, -0.47f), new Vector2(0.05f, -0.3f), SideSpeed, Angle.FromDegrees(-90)),
            _ => new HeadLayout(Droplets, new Vector2(0f, -0.42f), new Vector2(0f, -0.3f), 0f, Angle.Zero),
        };
    }

    private void Stop(EntityUid uid)
    {
        if (!_emitters.Remove(uid, out var emitters))
            return;

        _particles.RemoveParticle(emitters.Steam);
        _particles.RemoveParticle(emitters.Droplets);
    }
}
