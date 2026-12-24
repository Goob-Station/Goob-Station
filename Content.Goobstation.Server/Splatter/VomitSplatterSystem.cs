using System.Numerics;
using Content.Goobstation.Server.Stains;
using Content.Goobstation.Shared.Splatter;
using Content.Goobstation.Shared.Stains;
using Content.Shared.FixedPoint;
using Content.Shared.Medical;
using Content.Shared.Standing;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Goobstation.Server.Splatter;

public sealed partial class VomitSplatterSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SplatterSystem _splatter = default!;
    [Dependency] private StainSystem _stains = default!;

    private static readonly ProtoId<SplatterStylePrototype> VomitStyle = "Vomit";

    private const float SprayFraction = 0.35f;
    private const float MaxSprayVolume = 8f;
    private const float MinSprayVolume = 0.5f;
    private const float Spread = 0.4f;
    private const float GroundY = -0.27f;
    private const float SelfStainFraction = 0.3f;
    private const float SelfStainMax = 3f;

    [SubscribeLocalEvent]
    private void OnVomited(ref VomitedEvent args)
    {
        var uid = args.Uid;
        var solution = args.Solution;
        if (solution.Volume < FixedPoint2.New(MinSprayVolume) || _container.IsEntityOrParentInContainer(uid))
            return;

        var amount = FixedPoint2.Min(solution.Volume * SprayFraction, FixedPoint2.New(MaxSprayVolume));
        var pool = solution.SplitSolution(amount);
        var color = pool.GetColor(_proto);

        _stains.StainMob(uid, pool, MathF.Min(amount.Float() * SelfStainFraction, SelfStainMax), StainRegion.Body);

        if (!_splatter.TryCreateSpray(uid, VomitStyle, color, pool, _random.Next(), out var spray))
        {
            solution.AddSolution(pool, _proto);
            return;
        }

        var standing = !_standing.IsDown(uid);
        var facing = FacingVector((_transform.GetWorldRotation(uid) - spray.Rotation).GetCardinalDir());
        var mouth = standing
            ? new Vector2(facing.X * 0.1f, 0.21f + facing.Y * 0.04f)
            : new Vector2(facing.X * 0.25f, 0.02f);
        var groundY = standing ? GroundY : mouth.Y - 0.08f;
        var localGround = new Vector2(mouth.X, MathF.Min(groundY, mouth.Y - 0.05f));
        var height = mouth.Y - localGround.Y;
        var ground = spray.ToWorld(localGround);
        facing = spray.ToWorld(facing);
        var reach = standing ? 1.4f : 0.7f;
        var count = Math.Clamp((int) (amount.Float() * 2.5f), 8, 20);
        var baseAngle = MathF.Atan2(facing.Y, facing.X);

        for (var i = 0; i < count; i++)
        {
            var angle = baseAngle + (_random.NextFloat() - _random.NextFloat()) * Spread;
            var distance = 0.15f + (reach - 0.15f) * MathF.Pow(_random.NextFloat(), 0.7f);
            var target = spray.Origin + ground + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
            spray.Add(ground, height, target, 0.16f + distance * 0.24f, PickShape(), _random.NextFloat(0.6f, 1.4f));
        }

        spray.Direction = facing;
        spray.EmitOffset = ground;
        spray.EmitHeight = height;
        spray.Mist = 0.35f;
        spray.Chunks = 5;
        _splatter.Launch(spray);
    }

    private SplatterShape PickShape()
    {
        var roll = _random.NextFloat();
        return roll < 0.3f ? SplatterShape.Splat : roll < 0.7f ? SplatterShape.Drop : SplatterShape.Chunk;
    }

    private static Vector2 FacingVector(Direction direction)
    {
        return direction switch
        {
            Direction.North => new Vector2(0f, 1f),
            Direction.East => new Vector2(1f, 0f),
            Direction.West => new Vector2(-1f, 0f),
            _ => new Vector2(0f, -1f),
        };
    }
}
