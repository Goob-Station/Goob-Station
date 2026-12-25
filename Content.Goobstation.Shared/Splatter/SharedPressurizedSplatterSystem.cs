using System.Numerics;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Nutrition;
using Content.Shared.Random.Helpers;
using Content.Shared.Standing;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Splatter;

public abstract partial class SharedPressurizedSplatterSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedSplatterSystem _splatter = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StandingStateSystem _standing = default!;

    private const float SprayFraction = 0.5f;
    private const float MaxSprayVolume = 20f;
    private const float MinSprayVolume = 1f;
    private const float DropsPerUnit = 1.6f;
    private const int MinDrops = 8;
    private const int MaxDrops = 28;
    private const float MinReach = 0.2f;
    private const float BaseReach = 0.7f;
    private const float ReachPerUnit = 0.06f;
    private const float ForwardShare = 0.6f;
    private const float ForwardSpread = 0.9f;
    private const float StreakDistance = 1f;
    private const float SplatChance = 0.35f;
    private const float BaseTime = 0.3f;
    private const float TimePerTile = 0.15f;
    private const float TimeVariance = 0.35f;
    private const float FloorHeight = 0.08f;
    private const float StandingGroundY = -0.27f;
    private const float FoamMist = 1.5f;

    [SubscribeLocalEvent]
    private void OnSprayed(ref PressurizedSolutionSprayedEvent args)
    {
        var solution = args.Solution;
        if (!_timing.IsFirstTimePredicted || solution.Volume < FixedPoint2.New(MinSprayVolume))
            return;

        Soak(args.Container, args.Target, solution);

        if (_container.IsEntityOrParentInContainer(args.Target ?? args.Container))
            return;

        var amount = FixedPoint2.Min(solution.Volume * SprayFraction, FixedPoint2.New(MaxSprayVolume));
        var pool = solution.SplitSolution(amount);
        var seed = SharedRandomExtensions.HashCodeCombine((int) _timing.CurTick.Value, GetNetEntity(args.Container).Id);
        if (!_splatter.TryCreateSpray(args.Container, _splatter.StyleFor(pool), pool.GetColor(_proto), pool, seed, out var spray))
        {
            solution.AddSolution(pool, _proto);
            return;
        }

        var ground = Vector2.Zero;
        var height = FloorHeight;
        float? forward = null;
        if (args.Target is { } holder)
        {
            var facing = (_transform.GetWorldRotation(holder) - spray.Rotation).GetCardinalDir().ToVec();
            if (_standing.IsDown(holder))
            {
                ground = new Vector2(facing.X * 0.25f, -0.06f);
            }
            else
            {
                ground = new Vector2(facing.X * 0.18f, StandingGroundY);
                height = facing.Y * 0.05f - StandingGroundY;
            }

            ground = spray.ToWorld(ground);
            var aim = spray.ToWorld(facing);
            forward = MathF.Atan2(aim.Y, aim.X);
        }

        var units = amount.Float();
        var count = Math.Clamp((int) (units * DropsPerUnit), MinDrops, MaxDrops);
        var reach = BaseReach + units * ReachPerUnit;

        for (var i = 0; i < count; i++)
        {
            var angle = forward is { } baseAngle && spray.Prob(ForwardShare)
                ? baseAngle + (spray.NextFloat() - spray.NextFloat()) * ForwardSpread
                : spray.NextFloat() * MathF.Tau;
            var distance = MinReach + reach * MathF.Sqrt(spray.NextFloat());
            var target = spray.Origin + ground + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
            var time = BaseTime + distance * TimePerTile + spray.NextFloat(0f, TimeVariance);
            var shape = distance > StreakDistance
                ? SplatterShape.Streak
                : spray.Prob(SplatChance) ? SplatterShape.Splat : SplatterShape.Drop;
            spray.Add(ground, height, target, time, shape);
        }

        spray.Predictor = args.Target;
        spray.EmitOffset = ground;
        spray.EmitHeight = height;
        spray.Mist = FoamMist;
        _splatter.Launch(spray);
    }

    protected virtual void Soak(EntityUid container, EntityUid? target, Solution solution)
    {
    }
}
