using Content.Goobstation.Shared.Medical.Heart;
using System.Numerics;
using Content.Shared._Shitmed.Medical.Surgery.Bandages;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Random.Helpers;
using Content.Shared.Standing;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Splatter;

public abstract partial class SharedBleedingSplatterSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected IPrototypeManager ProtoMan = default!;
    [Dependency] protected SharedTransformSystem XformSystem = default!;
    [Dependency] protected SharedContainerSystem Containers = default!;
    [Dependency] protected StandingStateSystem Standing = default!;
    [Dependency] protected MobStateSystem MobState = default!;
    [Dependency] protected SharedSplatterSystem Splatter = default!;
    [Dependency] private CritHeartbeatRhythmSystem _rhythm = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    protected static readonly ProtoId<SplatterStylePrototype> BloodStyle = "Blood";

    protected const float StandingGroundY = -0.22f;
    protected const float LyingHeight = 0.07f;
    private const float MinFall = 0.05f;
    private const float MinBloodLevel = 0.01f;
    private const float MinBloodFactor = 0.5f;
    private const float FullSizeBlood = 300f;
    private const float MinVolumeFactor = 0.1f;
    private const int MaxDripsPerTick = 2;
    private const float StillRateBase = 0.2f;
    private const float StillRatePerBleed = 0.28f;
    private const float PerTileBase = 0.12f;
    private const float PerTilePerBleed = 0.24f;
    private const float LyingPerTileScale = 0.5f;
    private const float SmearMinBleed = 1.5f;
    private const float SmearMinSpeed = 0.3f;
    private const float SmearSpacingLight = 0.5f;
    private const float SmearSpacingHeavy = 0.38f;
    private const float SmearAlphaLight = 90f;
    private const float SmearAlphaHeavy = 250f;
    private const float SmearCapacityLight = 7f;
    private const float SmearCapacityHeavy = 20f;
    private const float SmearRefillLight = 0.2f;
    private const float SmearRefillHeavy = 14f;
    private const float SmearCutoff = 0.25f;
    private const float SmearFadeFloor = 0.4f;
    private const float ArterialFraction = 0.6f;
    private const float Heartbeat = 1.05f;

    private const int SaltDripCount = 1;
    private const int SaltDrips = 2;
    private const int SaltSpurt = 4;
    private const int SaltPhase = 5;
    private const int SaltSpurtAngle = 6;
    private const float TeardropMinSpeed = 2.6f;
    private const float TeardropChance = 0.55f;
    private const float TeardropScale = 0.8f;
    private const float LimbSpurtWobble = 0.7f;
    private const float WoundSpurtWobble = 1.6f;

    private readonly List<(BodyPartType Type, BodyPartSymmetry Symmetry, float Weight)> _parts = new();

    private EntityQuery<BandagedLimbComponent> _bandagedQuery;
    private EntityQuery<WoundableComponent> _woundableQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;
    private EntityQuery<PullableComponent> _pullableQuery;
    private EntityQuery<DragSmearComponent> _smearQuery;

    public override void Initialize()
    {
        base.Initialize();

        UpdatesAfter.Add(typeof(SharedPhysicsSystem));

        _bandagedQuery = GetEntityQuery<BandagedLimbComponent>();
        _woundableQuery = GetEntityQuery<WoundableComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();
        _pullableQuery = GetEntityQuery<PullableComponent>();
        _smearQuery = GetEntityQuery<DragSmearComponent>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!Timing.IsFirstTimePredicted)
            return;

        var tick = Timing.CurTick.Value;
        var dt = (float) Timing.TickPeriod.TotalSeconds;

        var query = EntityQueryEnumerator<BloodstreamComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var blood, out var xform))
        {
            if (blood.BleedAmount <= 0f || xform.GridUid == null)
                continue;

            var predictor = PredictorCandidate(uid);
            if (!ShouldSimulate(uid, predictor)
                || Containers.IsEntityOrParentInContainer(uid, xform: xform)
                || !HasBlood(uid))
                continue;

            Simulate(uid, blood, xform, predictor, tick, dt);
        }
    }

    protected abstract bool ShouldSimulate(EntityUid uid, EntityUid predictor);

    protected virtual Solution TakeDripBlood(EntityUid uid, BloodstreamComponent blood, float rate, int drops)
    {
        return new Solution();
    }

    protected virtual Solution TakeSpurtBlood(EntityUid uid, BloodstreamComponent blood, int count)
    {
        return new Solution();
    }

    protected bool HasBlood(EntityUid uid)
    {
        return _bloodstream.GetBloodLevel(uid) > MinBloodLevel;
    }

    protected float BloodFactor(EntityUid uid)
    {
        var level = Math.Clamp(_bloodstream.GetBloodLevel(uid), 0f, 1f);
        return MinBloodFactor + (1f - MinBloodFactor) * level;
    }

    protected static float VolumeFactor(BloodstreamComponent blood)
    {
        return Math.Clamp(Reference(blood).Volume.Float() / (FullSizeBlood * blood.VolumeScale), MinVolumeFactor, 1f) * blood.VolumeScale;
    }

    protected static float DropScale(BloodstreamComponent blood)
    {
        return MathF.Sqrt(VolumeFactor(blood));
    }

    protected EntityUid PredictorCandidate(EntityUid uid)
    {
        return _pullableQuery.TryComp(uid, out var pullable) && pullable.Puller is { } puller ? puller : uid;
    }

    private void Simulate(EntityUid uid, BloodstreamComponent blood, TransformComponent xform, EntityUid predictor, uint tick, float dt)
    {
        var net = GetNetEntity(uid);
        var bleed = ExposedBleed(uid, blood);
        if (bleed <= 0f)
            return;

        var standing = !Standing.IsDown(uid);
        var velocity = _physicsQuery.TryComp(uid, out var body) ? body.LinearVelocity : Vector2.Zero;
        var speed = velocity.Length();
        var bloodFactor = BloodFactor(uid);

        var perTile = (PerTileBase + bleed * PerTilePerBleed) * (standing ? 1f : LyingPerTileScale);
        var rate = (StillRateBase + bleed * StillRatePerBleed + perTile * speed) * bloodFactor * VolumeFactor(blood);
        var expected = rate * dt;
        var drips = (int) expected;
        if (Hash01(tick, net, SaltDripCount) < expected - drips)
            drips++;
        drips = Math.Min(drips, MaxDripsPerTick);

        var smearStrength = SmearStrength(blood, bleed);
        var smearVariant = Math.Clamp((int) (smearStrength * SplatterShapes.SmearStrengths), 0, SplatterShapes.SmearStrengths - 1);
        var smearOffset = Vector2.Zero;
        var smearSpacing = 0f;
        var smearIntensity = 0f;
        var smear = !standing
            && smearStrength >= 0f
            && speed > SmearMinSpeed
            && CrossedSmearLine(xform, velocity / speed, speed * dt, smearVariant, out smearOffset, out smearSpacing)
            && TryUseSmear(uid, smearStrength, DropScale(blood), out smearIntensity);

        var crit = MobState.IsCritical(uid);
        var rhythmic = crit || HasComp<HeartRateComponent>(uid);
        var period = rhythmic ? _rhythm.GetPeriod(uid) : Math.Max(1u, (uint) MathF.Round(Heartbeat / dt));
        var spurt = CanSpurt(uid, blood, bleed)
            && (rhythmic ? _rhythm.IsBeat(uid, tick) : IsHeartbeat(tick, net, period));

        if (drips == 0 && !smear && !spurt)
            return;

        CollectBleedingParts(uid);
        var facing = Facing(xform);
        var color = BloodColor(blood);

        if (drips > 0 || smear)
        {
            var count = drips + (smear ? 1 : 0);
            var pool = TakeDripBlood(uid, blood, rate, count);
            if (Splatter.TryCreateSpray(uid, BloodStyle, color, pool, Seed(tick, net, SaltDrips), out var spray))
            {
                spray.Predictor = predictor;
                spray.Inherit = 1f;
                spray.Scale = DropScale(blood);
                for (var i = 0; i < drips; i++)
                {
                    AddDrip(spray, standing, facing, bleed);
                }

                if (smear)
                {
                    var fade = SmearFadeFloor + (1f - SmearFadeFloor) * smearIntensity;
                    var alpha = (byte) ((SmearAlphaLight + (SmearAlphaHeavy - SmearAlphaLight) * smearStrength) * fade);
                    spray.Add(smearOffset, 0f, spray.Origin + smearOffset, 0f, SplatterShape.Smear, 1.5f, alpha, smearVariant, smearSpacing * 2f);
                    spray.Direction = velocity / speed;
                }

                Splatter.Launch(spray);
            }
        }

        if (spurt)
            Spurt(uid, blood, bleed, predictor, standing, facing, crit, bloodFactor, color, tick, net, period);
    }

    private float SmearStrength(BloodstreamComponent blood, float bleed)
    {
        bleed *= VolumeFactor(blood);
        if (bleed < SmearMinBleed)
            return -1f;

        var heavy = MathF.Max(SmearMinBleed + 0.01f, blood.MaxBleedAmount * 0.8f);
        return Math.Clamp((bleed - SmearMinBleed) / (heavy - SmearMinBleed), 0f, 1f);
    }

    private bool TryUseSmear(EntityUid uid, float strength, float scale, out float intensity)
    {
        var now = Timing.CurTime;
        var capacity = (SmearCapacityLight + (SmearCapacityHeavy - SmearCapacityLight) * strength) * scale;
        var wetness = capacity;

        if (_smearQuery.TryComp(uid, out var smear))
        {
            var refill = (SmearRefillLight + (SmearRefillHeavy - SmearRefillLight) * strength * strength * strength) * scale;
            var elapsed = MathF.Max(0f, (float) (now - smear.LastSmear).TotalSeconds);
            wetness = MathF.Min(capacity, smear.Wetness + refill * elapsed);
        }
        else if (_net.IsServer)
        {
            smear = EnsureComp<DragSmearComponent>(uid);
        }

        intensity = wetness / capacity;
        if (intensity < SmearCutoff)
            return false;

        if (smear == null)
            return true;

        wetness -= intensity;
        smear.Wetness = wetness < capacity * SmearCutoff ? 0f : wetness;
        smear.LastSmear = now;
        Dirty(uid, smear);
        return true;
    }

    private bool CrossedSmearLine(
        TransformComponent xform,
        Vector2 direction,
        float distance,
        int variant,
        out Vector2 offset,
        out float spacing)
    {
        var position = XformSystem.GetWorldPosition(xform);
        if (xform.GridUid is { } grid)
            position = Vector2.Transform(position, XformSystem.GetInvWorldMatrix(grid));

        var local = (-GridRotation(xform)).RotateVec(direction);
        var axis = local.GetDir().ToVec();
        var heading = Vector2.Dot(local, axis);
        var place = Vector2.Dot(position, axis);

        var step = SmearSpacingLight + (SmearSpacingHeavy - SmearSpacingLight) * variant / (SplatterShapes.SmearStrengths - 1);
        var passed = (place - MathF.Floor(place / step) * step) / heading;

        offset = direction * -passed;
        spacing = step / heading;
        return passed < distance;
    }

    private void AddDrip(SplatterSpray spray, bool standing, Direction facing, float bleed)
    {
        Vector2 land;
        float height;
        if (standing)
        {
            var anchor = Anchor(PickPart(spray), facing);
            land = new Vector2(anchor.X * 0.8f + spray.NextFloat(-0.1f, 0.1f),
                MathF.Min(StandingGroundY + spray.NextFloat(-0.06f, 0.06f), anchor.Y - MinFall));
            height = anchor.Y - land.Y;
        }
        else
        {
            land = LyingAnchor(spray);
            height = LyingHeight;
        }

        land = spray.ToWorld(land);
        var shape = PickDripShape(spray, bleed, standing);
        var scale = 1f;
        var teardrop = spray.Prob(TeardropChance);
        if (teardrop && standing && spray.Velocity.LengthSquared() > TeardropMinSpeed * TeardropMinSpeed)
        {
            shape = SplatterShape.Streak;
            scale = TeardropScale;
        }

        spray.Add(land, height, spray.Origin + land, FallTime(height), shape, scale: scale);
    }

    private static SplatterShape PickDripShape(SplatterSpray spray, float bleed, bool standing)
    {
        var roll = spray.NextFloat();
        if (!standing)
            bleed *= 0.6f;

        if (bleed < 1.5f)
            return roll < 0.75f ? SplatterShape.Drip : SplatterShape.Drop;

        if (bleed < 5f)
            return roll < 0.4f ? SplatterShape.Drip : roll < 0.92f ? SplatterShape.Drop : SplatterShape.Splat;

        return roll < 0.2f ? SplatterShape.Drip : roll < 0.72f ? SplatterShape.Drop : SplatterShape.Splat;
    }

    protected bool CanSpurt(EntityUid uid, BloodstreamComponent blood, float bleed)
    {
        return blood.MaxBleedAmount > 0f
            && bleed >= blood.MaxBleedAmount * ArterialFraction
            && !MobState.IsDead(uid);
    }

    private static bool IsHeartbeat(uint tick, NetEntity net, uint period)
    {
        var phase = (uint) (Hash01(0, net, SaltPhase) * period);
        return (tick + phase) % period == 0;
    }

    private void Spurt(
        EntityUid uid,
        BloodstreamComponent blood,
        float bleed,
        EntityUid predictor,
        bool standing,
        Direction facing,
        bool crit,
        float bloodFactor,
        Color color,
        uint tick,
        NetEntity net,
        uint period)
    {
        var threshold = blood.MaxBleedAmount * ArterialFraction;
        var strength = Math.Clamp((bleed - threshold) / MathF.Max(0.01f, blood.MaxBleedAmount - threshold), 0f, 1f);
        var volume = VolumeFactor(blood);
        var scale = DropScale(blood);
        var count = Math.Max((int) MathF.Ceiling(3f * volume), (int) MathF.Round((4f + strength * 3f) * (crit ? 0.6f : 1f) * bloodFactor * volume));
        var pool = TakeSpurtBlood(uid, blood, count);

        if (!Splatter.TryCreateSpray(uid, BloodStyle, color, pool, Seed(tick, net, SaltSpurt), out var spray))
            return;

        spray.Predictor = predictor;
        spray.Scale = scale;

        var part = PickPart(spray);
        var anchor = standing ? Anchor(part, facing) : LyingAnchor(spray);
        var (localGround, height) = WoundOrigin(anchor, standing);
        var ground = spray.ToWorld(localGround);

        var beat = tick / period;
        var outward = Outward(part, facing);
        var baseAngle = outward is { } limbOutward
            ? spray.ToWorld(limbOutward).ToAngle().Theta
            : Hash01(0, net, SaltSpurtAngle) * MathF.Tau;
        var wobble = (Hash01(beat, net, SaltSpurtAngle) * 2f - 1f) * (outward != null ? LimbSpurtWobble : WoundSpurtWobble);
        var angle = new Angle(baseAngle + wobble);
        var reach = (crit ? 0.9f : 1.5f) * (0.7f + 0.3f * bloodFactor) * scale;

        for (var i = 0; i < count; i++)
        {
            var t = (i + spray.NextFloat(0f, 0.7f)) / count;
            var distance = 0.3f + t * (reach - 0.3f);
            var direction = new Angle(angle.Theta + spray.NextFloat(-0.12f, 0.12f)).ToVec();
            var shape = distance > 0.6f ? SplatterShape.Streak : SplatterShape.Drop;
            spray.Add(ground, height, spray.Origin + ground + direction * distance, 0.14f + distance * 0.2f, shape);
        }

        spray.Direction = angle.ToVec();
        spray.EmitOffset = ground;
        spray.EmitHeight = height;
        spray.Mist = 0.2f * volume;
        Splatter.Launch(spray);
    }

    protected void AddCone(
        SplatterSpray spray,
        Vector2 ground,
        float height,
        Vector2 direction,
        float spread,
        int count,
        float minDistance,
        float maxDistance,
        float baseTime,
        float timePerTile,
        float splatChance,
        float scale = 1f)
    {
        var baseAngle = MathF.Atan2(direction.Y, direction.X);
        for (var i = 0; i < count; i++)
        {
            var angle = baseAngle + (spray.NextFloat() - spray.NextFloat()) * spread;
            var distance = minDistance + (maxDistance - minDistance) * MathF.Sqrt(spray.NextFloat());
            var target = spray.Origin + ground + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
            spray.Add(ground, height, target, baseTime + distance * timePerTile, PickSprayShape(spray, distance, splatChance), scale: scale);
        }
    }

    private static SplatterShape PickSprayShape(SplatterSpray spray, float distance, float splatChance)
    {
        if (spray.Prob(splatChance))
            return SplatterShape.Splat;

        if (distance > 0.5f)
            return spray.Prob(0.7f) ? SplatterShape.Streak : SplatterShape.Drop;

        return spray.Prob(0.5f) ? SplatterShape.Drop : SplatterShape.Drip;
    }

    protected Color BloodColor(BloodstreamComponent blood)
    {
        return Reference(blood).GetColor(ProtoMan);
    }

    protected static Solution Reference(BloodstreamComponent blood)
    {
        return blood.BloodReferenceSolution;
    }

    protected float FallTime(float height)
    {
        var gravity = ProtoMan.Resolve(BloodStyle, out var style) ? style.Gravity : 9f;
        return MathF.Sqrt(2f * MathF.Max(height, 0.01f) / gravity);
    }

    protected Direction Facing(TransformComponent xform)
    {
        return (XformSystem.GetWorldRotation(xform) - GridRotation(xform)).GetCardinalDir();
    }

    protected Angle GridRotation(TransformComponent xform)
    {
        return xform.GridUid is { } grid ? XformSystem.GetWorldRotation(grid) : Angle.Zero;
    }

    protected static Vector2 LyingAnchor(SplatterSpray spray)
    {
        return new Vector2(spray.NextFloat(-0.25f, 0.25f), spray.NextFloat(-0.12f, 0.02f));
    }

    protected static (Vector2 Ground, float Height) WoundOrigin(Vector2 anchor, bool standing)
    {
        if (!standing)
            return (anchor, LyingHeight);

        var groundY = MathF.Min(StandingGroundY, anchor.Y - MinFall);
        return (new Vector2(anchor.X, groundY), anchor.Y - groundY);
    }

    protected float ExposedBleed(EntityUid uid, BloodstreamComponent blood)
    {
        var constant = blood.BleedAmountNotFromWounds;
        var exposed = 0f;
        var covered = 0f;
        var anyBandaged = false;
        var chestBandaged = false;
        var openTrauma = false;
        var bandagedTrauma = false;

        foreach (var (partUid, part) in _body.GetBodyChildren(uid))
        {
            var bandaged = _bandagedQuery.HasComp(partUid);
            anyBandaged |= bandaged;
            chestBandaged |= bandaged && part.PartType == BodyPartType.Chest;

            if (constant > 0f && HasBleedingTrauma(partUid))
            {
                openTrauma |= !bandaged;
                bandagedTrauma |= bandaged;
            }

            if (!_woundableQuery.TryComp(partUid, out var woundable))
                continue;

            if (bandaged)
                covered += woundable.Bleeds.Float();
            else
                exposed += woundable.Bleeds.Float();
        }

        if (!anyBandaged)
            return blood.BleedAmount;

        if (!openTrauma && (bandagedTrauma || chestBandaged))
            covered += constant;
        else
            exposed += constant;

        var total = exposed + covered;
        return total > 0f ? blood.BleedAmount * exposed / total : blood.BleedAmount;
    }

    private bool HasBleedingTrauma(EntityUid part)
    {
        if (!_trauma.TryGetWoundableTrauma(part, out var traumas))
            return false;

        foreach (var trauma in traumas)
        {
            if (HasComp<TraumaBloodlossComponent>(trauma))
                return true;
        }

        return false;
    }

    protected void CollectBleedingParts(EntityUid body)
    {
        _parts.Clear();
        foreach (var (partUid, part) in _body.GetBodyChildren(body))
        {
            if (_bandagedQuery.HasComp(partUid)
                || !_woundableQuery.TryComp(partUid, out var woundable)
                || woundable.Bleeds <= FixedPoint2.Zero)
                continue;

            _parts.Add((part.PartType, part.Symmetry, woundable.Bleeds.Float()));
        }
    }

    protected BodyPartType MostBleedingPart(EntityUid body)
    {
        CollectBleedingParts(body);
        var best = BodyPartType.Chest;
        var weight = 0f;
        foreach (var part in _parts)
        {
            if (part.Weight <= weight)
                continue;

            best = part.Type;
            weight = part.Weight;
        }

        return best;
    }

    protected (BodyPartType Type, BodyPartSymmetry Symmetry) PickPart(SplatterSpray spray)
    {
        if (_parts.Count == 0)
            return (BodyPartType.Chest, BodyPartSymmetry.None);

        var total = 0f;
        foreach (var part in _parts)
        {
            total += part.Weight;
        }

        var roll = spray.NextFloat() * total;
        foreach (var part in _parts)
        {
            roll -= part.Weight;
            if (roll <= 0f)
                return (part.Type, part.Symmetry);
        }

        var last = _parts[^1];
        return (last.Type, last.Symmetry);
    }

    protected static Vector2 Anchor((BodyPartType Type, BodyPartSymmetry Symmetry) part, Direction facing)
    {
        var (lateral, y) = part.Type switch
        {
            BodyPartType.Head => (0f, 0.24f),
            BodyPartType.Chest => (0f, 0.06f),
            BodyPartType.Groin => (0f, -0.08f),
            BodyPartType.Arm => (0.16f, 0.02f),
            BodyPartType.Hand => (0.19f, -0.1f),
            BodyPartType.Leg => (0.07f, -0.24f),
            BodyPartType.Foot => (0.07f, -0.38f),
            BodyPartType.Tail => (0f, -0.14f),
            _ => (0f, 0f),
        };

        return new Vector2(lateral * LateralSign(part.Symmetry, facing), y);
    }

    protected static Vector2? Outward((BodyPartType Type, BodyPartSymmetry Symmetry) part, Direction facing)
    {
        var side = LateralSign(part.Symmetry, facing);
        var outward = part.Type switch
        {
            BodyPartType.Arm or BodyPartType.Hand => new Vector2(side, 0.15f),
            BodyPartType.Leg or BodyPartType.Foot => new Vector2(side * 0.6f, -0.8f),
            _ => Vector2.Zero,
        };

        return outward.LengthSquared() > 0.01f ? Vector2.Normalize(outward) : null;
    }

    private static float LateralSign(BodyPartSymmetry symmetry, Direction facing)
    {
        var side = symmetry switch
        {
            BodyPartSymmetry.Left => 1f,
            BodyPartSymmetry.Right => -1f,
            _ => 0f,
        };

        return facing switch
        {
            Direction.South => side,
            Direction.North => -side,
            _ => side * 0.25f,
        };
    }

    private static int Seed(uint tick, NetEntity net, int salt)
    {
        return SharedRandomExtensions.HashCodeCombine((int) tick, net.Id, salt);
    }

    private static float Hash01(uint tick, NetEntity net, int salt)
    {
        unchecked
        {
            var h = tick * 0x9E3779B1u ^ (uint) net.Id * 0x85EBCA77u ^ (uint) salt * 0xC2B2AE3Du;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            h *= 0x297A2D39u;
            h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
