using System.Numerics;
using Content.Goobstation.Common.Bloodstream;
using Content.Goobstation.Common.Medical;
using Content.Goobstation.Server.Stains;
using Content.Goobstation.Shared.Stains;
using Content.Goobstation.Shared.Splatter;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Random;

namespace Content.Goobstation.Server.Splatter;

public sealed partial class BleedingSplatterSystem : SharedBleedingSplatterSystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private StainSystem _stains = default!;

    private const float UpdateInterval = 0.1f;
    private const float GushThreshold = 2.5f;
    private const float HitMinDamage = 3f;
    private const float SharpBleedRatio = 0.25f;
    private const float RangedDistanceSquared = 4f;
    private const float ExitOffset = 0.14f;
    private const int BackSpatter = 2;
    private const float BurstMinVolume = 20f;
    private const float MinDropVolume = 0.02f;
    private const float AttackerStainRangeSquared = 3.24f;
    private const float SoakPerBleed = 0.05f;
    private const float HitMinScale = 0.8f;
    private const float HitMaxScale = 1.05f;
    private const float HitMaxScaleDamage = 40f;
    private const float SeveredLimbScale = 1.1f;
    private const float DestroyedLimbScale = 1.25f;
    private const float BurstScale = 1.2f;

    private static readonly TimeSpan HitMemory = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LimbBleedTime = TimeSpan.FromSeconds(14);
    private static readonly TimeSpan SoakInterval = TimeSpan.FromSeconds(1);

    private EntityQuery<BleedingSplatterComponent> _stateQuery;
    private EntityQuery<HandsComponent> _handsQuery;

    private float _accumulator;

    public override void Initialize()
    {
        base.Initialize();

        _stateQuery = GetEntityQuery<BleedingSplatterComponent>();
        _handsQuery = GetEntityQuery<HandsComponent>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _accumulator += frameTime;
        if (_accumulator < UpdateInterval)
            return;

        _accumulator = 0f;
        var now = Timing.CurTime;

        var query = EntityQueryEnumerator<BloodstreamComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var blood, out var xform))
        {
            if (!_stateQuery.TryComp(uid, out var state))
            {
                if (blood.BleedAmount <= 0f)
                    continue;

                state = EnsureComp<BleedingSplatterComponent>(uid);
            }

            TrackReservoir(uid, blood, state, xform, now);
        }

        var limbs = EntityQueryEnumerator<BleedingLimbComponent, TransformComponent>();
        while (limbs.MoveNext(out var uid, out var limb, out var xform))
        {
            UpdateLimb(uid, limb, xform, now);
        }
    }

    protected override bool ShouldSimulate(EntityUid uid, EntityUid predictor)
    {
        return true;
    }

    protected override Solution TakeDripBlood(EntityUid uid, BloodstreamComponent blood, float rate, int drops)
    {
        if (!_solution.TryGetSolution(uid, blood.BloodTemporarySolutionName, out var reservoir, out var solution))
            return new Solution();

        var secondsLeft = MathF.Max(0.2f, (float) (blood.NextUpdate - Timing.CurTime).TotalSeconds);
        var perDrop = solution.Volume.Float() / MathF.Max(1f, rate * secondsLeft);
        return TakeBlood(uid, blood, reservoir.Value, perDrop * drops, drops);
    }

    protected override Solution TakeSpurtBlood(EntityUid uid, BloodstreamComponent blood, int count)
    {
        if (!_solution.TryGetSolution(uid, blood.BloodTemporarySolutionName, out var reservoir, out var solution))
            return new Solution();

        return TakeBlood(uid, blood, reservoir.Value, solution.Volume.Float() * 0.3f, count);
    }

    [SubscribeLocalEvent]
    private void OnBleedingHit(Entity<BloodstreamComponent> ent, ref BleedingHitEvent args)
    {
        if (args.BleedDamage <= 0f || args.Damage <= 0f || ent.Comp.MaxBleedAmount <= 0f)
            return;

        var sharpness = Math.Clamp(args.BleedDamage / args.Damage / SharpBleedRatio, 0.25f, 1f);
        var damage = args.Damage * sharpness;
        if (damage < HitMinDamage)
            return;

        var now = Timing.CurTime;
        var xform = Transform(ent);
        var direction = Vector2.Zero;
        if (args.Origin is { } origin && origin != ent.Owner && !TerminatingOrDeleted(origin))
            direction = XformSystem.GetWorldPosition(xform) - XformSystem.GetWorldPosition(origin);

        var ranged = direction.LengthSquared() > RangedDistanceSquared;

        direction = direction.LengthSquared() > 0.0001f ? Vector2.Normalize(direction) : _random.NextAngle().ToVec();

        if (args.Origin is { } attacker
            && attacker != ent.Owner
            && !TerminatingOrDeleted(attacker)
            && (XformSystem.GetWorldPosition(xform) - XformSystem.GetWorldPosition(attacker)).LengthSquared() < AttackerStainRangeSquared)
            StainAttacker(attacker, ent.Comp, damage);

        var state = EnsureComp<BleedingSplatterComponent>(ent);
        state.LastHitDirection = direction;
        state.LastHitTime = now;
        state.IdleSince = now;
        InitializeState(ent, state);

        if (!HasBlood(ent)
            || !_solution.TryGetSolution(ent.Owner, ent.Comp.BloodSolutionName, out var bloodEnt, out _))
            return;

        var volume = VolumeFactor(ent.Comp);
        var dropScale = DropScale(ent.Comp);
        var count = Math.Clamp((int) (damage * 0.3f * BloodFactor(ent) * volume), (int) MathF.Ceiling(2f * volume), 10);
        var pool = TakeBlood(ent, ent.Comp, bloodEnt.Value, MathF.Min(damage * 0.035f, 1.6f) * ent.Comp.VolumeScale, count);
        if (!Splatter.TryCreateSpray(ent, BloodStyle, BloodColor(ent.Comp), pool, _random.Next(), out var spray))
            return;

        spray.Scale = dropScale;
        var standing = !Standing.IsDown(ent.Owner);
        var anchor = standing
            ? new Vector2(spray.NextFloat(-0.08f, 0.08f), spray.NextFloat(0f, 0.14f))
            : LyingAnchor(spray);
        var (localGround, height) = WoundOrigin(anchor, standing);
        var ground = spray.ToWorld(localGround);
        var reach = MathF.Min(0.4f + damage * 0.03f, 1.8f) * dropScale;
        var scale = HitMinScale + (HitMaxScale - HitMinScale) * MathF.Min(damage / HitMaxScaleDamage, 1f);

        if (ranged)
        {
            var exit = ground + direction * ExitOffset;
            AddCone(spray, exit, height, direction, 0.28f, count, 0.35f, MathF.Min(reach * 1.4f, 2.4f), 0.08f, 0.14f, 0.03f, scale);
            AddCone(spray, ground - direction * ExitOffset, height, -direction, 0.6f, BackSpatter, 0.15f, 0.45f, 0.06f, 0.14f, 0f);
            ground = exit;
        }
        else
        {
            AddCone(spray, ground, height, direction, 0.45f, count, 0.25f, reach, 0.1f, 0.16f, 0.08f, scale);
        }

        spray.Direction = direction;
        spray.EmitOffset = ground;
        spray.EmitHeight = height;
        spray.Mist = Math.Clamp(damage / 40f, 0.15f, 0.9f) * volume;
        Splatter.Launch(spray);
    }

    [SubscribeLocalEvent]
    private void OnLimbSevered(Entity<BloodstreamComponent> ent, ref LimbSeveredEvent args)
    {
        if (ent.Comp.MaxBleedAmount <= 0f
            || !HasBlood(ent)
            || !TryComp<BodyPartComponent>(args.Part, out var part)
            || !_solution.TryGetSolution(ent.Owner, ent.Comp.BloodSolutionName, out var bloodEnt, out _))
            return;

        var now = Timing.CurTime;
        var xform = Transform(ent);
        var standing = !Standing.IsDown(ent.Owner);
        var facing = Facing(xform);
        var key = (part.PartType, part.Symmetry);
        var state = EnsureComp<BleedingSplatterComponent>(ent);
        state.IdleSince = now;
        InitializeState(ent, state);

        var color = BloodColor(ent.Comp);
        var factor = BloodFactor(ent);
        var count = (int) ((args.Destroyed ? 26 : 18) * factor * ent.Comp.VolumeScale);
        var pool = TakeBlood(ent, ent.Comp, bloodEnt.Value, (args.Destroyed ? 5f : 3.5f) * ent.Comp.VolumeScale, count);

        if (Splatter.TryCreateSpray(ent, BloodStyle, color, pool, _random.Next(), out var spray))
        {
            spray.Scale = DropScale(ent.Comp);
            var anchor = standing ? Anchor(key, facing) : LyingAnchor(spray);
            var (localGround, height) = WoundOrigin(anchor, standing);
            var ground = spray.ToWorld(localGround);
            var outward = Outward(key, facing);
            var direction = RecentHitDirection(state, now)
                ?? (outward is { } localOutward ? spray.ToWorld(localOutward) : _random.NextAngle().ToVec());

            AddCone(spray, ground, height, direction, 0.7f, count, 0.3f, 1.4f + 0.5f * factor, 0.16f, 0.2f, 0.22f, args.Destroyed ? DestroyedLimbScale : SeveredLimbScale);
            spray.Direction = direction;
            spray.EmitOffset = ground;
            spray.EmitHeight = height;
            spray.Mist = args.Destroyed ? 0.9f : 0.75f;
            spray.Chunks = (byte) (args.Destroyed ? 9 : 4);
            Splatter.Launch(spray);
        }

        if (args.Destroyed || TerminatingOrDeleted(args.Part))
            return;

        var blood = TakeBlood(ent, ent.Comp, bloodEnt.Value, 2f * ent.Comp.VolumeScale, 1);
        if (blood.Volume <= FixedPoint2.Zero)
            return;

        var limb = EnsureComp<BleedingLimbComponent>(args.Part);
        limb.Start = now;
        limb.End = now + LimbBleedTime;
        limb.NextDrip = now;
        limb.Color = color;
        limb.Blood = blood;
    }

    [SubscribeLocalEvent]
    private void OnBloodBurst(Entity<BloodstreamComponent> ent, ref BloodBurstEvent args)
    {
        if (args.Volume < BurstMinVolume)
            return;

        var count = Math.Clamp((int) (args.Volume / 7f), 14, 38);
        var pool = Reference(ent.Comp).Clone();
        pool.ScaleTo(FixedPoint2.New(MathF.Min(args.Volume * 0.04f, 6f * ent.Comp.VolumeScale)));

        if (!Splatter.TryCreateSpray(ent, BloodStyle, BloodColor(ent.Comp), pool, _random.Next(), out var spray))
            return;

        spray.Scale = DropScale(ent.Comp);
        var ground = spray.ToWorld(new Vector2(0f, -0.1f));
        const float height = 0.32f;
        AddCone(spray, ground, height, _random.NextAngle().ToVec(), MathF.PI, count, 0.3f, 2.4f, 0.2f, 0.2f, 0.3f, BurstScale);
        spray.Direction = Vector2.Zero;
        spray.EmitOffset = ground;
        spray.EmitHeight = height;
        spray.Mist = 1f;
        spray.Chunks = 12;
        Splatter.Launch(spray);
    }

    private void TrackReservoir(EntityUid uid, BloodstreamComponent blood, BleedingSplatterComponent state, TransformComponent xform, TimeSpan now)
    {
        if (blood.BleedAmount > 0f)
        {
            state.IdleSince = now;
        }
        else if (now - state.IdleSince > IdleTimeout)
        {
            RemCompDeferred<BleedingSplatterComponent>(uid);
            RemCompDeferred<DragSmearComponent>(uid);
            return;
        }

        if (xform.GridUid == null
            || Containers.IsEntityOrParentInContainer(uid, xform: xform)
            || !_solution.TryGetSolution(uid, blood.BloodTemporarySolutionName, out var reservoirEnt, out var reservoir))
            return;

        InitializeState((uid, blood), state);

        var expected = FixedPoint2.Zero;
        if (blood.NextUpdate != state.LastBleedTick)
        {
            state.LastBleedTick = blood.NextUpdate;
            expected = FixedPoint2.New((blood.BleedAmount * 2f + 0.5f) * blood.VolumeScale);
        }

        var bleed = ExposedBleed(uid, blood);
        if (bleed > 0f && now >= state.NextSoak && HasBlood(uid))
        {
            state.NextSoak = now + SoakInterval;
            _stains.StainMob(uid, Reference(blood), bleed * SoakPerBleed, SoakRegion(MostBleedingPart(uid)));
        }

        var gained = reservoir.Volume - state.LastReservoir;
        var excess = gained - expected;
        if (excess >= GushThreshold * blood.VolumeScale && HasBlood(uid))
            Gush(uid, blood, state, reservoirEnt.Value, excess.Float(), now);
        else if (gained > FixedPoint2.Zero && bleed < blood.BleedAmount)
            _solution.SplitSolution(reservoirEnt.Value, gained * (1f - bleed / blood.BleedAmount));

        state.LastReservoir = reservoir.Volume;
    }

    private void InitializeState(Entity<BloodstreamComponent> ent, BleedingSplatterComponent state)
    {
        if (state.Initialized)
            return;

        state.Initialized = true;
        state.LastBleedTick = ent.Comp.NextUpdate;
        state.LastReservoir = _solution.TryGetSolution(ent.Owner, ent.Comp.BloodTemporarySolutionName, out _, out var reservoir)
            ? reservoir.Volume
            : FixedPoint2.Zero;
    }

    private void Gush(
        EntityUid uid,
        BloodstreamComponent blood,
        BleedingSplatterComponent state,
        Entity<SolutionComponent> reservoir,
        float amount,
        TimeSpan now)
    {
        var direction = RecentHitDirection(state, now) ?? _random.NextAngle().ToVec();
        var relative = amount / blood.VolumeScale;
        var factor = BloodFactor(uid);
        var volume = VolumeFactor(blood);
        var dropScale = DropScale(blood);
        var count = Math.Clamp((int) (relative * 1.7f * factor * volume), (int) MathF.Ceiling(3f * volume), 12);
        var pool = TakeBlood(uid, blood, reservoir, amount * 0.85f, count);
        if (!Splatter.TryCreateSpray(uid, BloodStyle, BloodColor(blood), pool, _random.Next(), out var spray))
            return;

        spray.Scale = dropScale;
        var standing = !Standing.IsDown(uid);
        var anchor = standing ? new Vector2(0f, 0.06f) : LyingAnchor(spray);
        var (localGround, height) = WoundOrigin(anchor, standing);
        var ground = spray.ToWorld(localGround);

        AddCone(spray, ground, height, direction, 0.8f, count, 0.2f, MathF.Min(0.45f + relative * 0.08f, 1.4f) * (0.7f + 0.3f * factor) * dropScale, 0.18f, 0.22f, 0.12f);
        spray.Direction = direction;
        spray.EmitOffset = ground;
        spray.EmitHeight = height;
        spray.Mist = Math.Clamp(relative / 7f, 0.2f, 0.9f) * volume;
        Splatter.Launch(spray);
    }

    private void UpdateLimb(EntityUid uid, BleedingLimbComponent limb, TransformComponent xform, TimeSpan now)
    {
        if (now >= limb.End || limb.Blood.Volume <= FixedPoint2.Zero)
        {
            RemCompDeferred<BleedingLimbComponent>(uid);
            return;
        }

        if (now < limb.NextDrip)
            return;

        var total = MathF.Max(0.1f, (float) (limb.End - limb.Start).TotalSeconds);
        var progress = Math.Clamp((float) (now - limb.Start).TotalSeconds / total, 0f, 1f);
        limb.NextDrip = now + TimeSpan.FromSeconds((0.25f + progress * 1.0f) * _random.NextFloat(0.7f, 1.3f));

        var held = false;
        if (Containers.TryGetContainingContainer(uid, out var container))
        {
            if (!_handsQuery.HasComp(container.Owner))
                return;

            held = true;
        }

        var amount = FixedPoint2.Min(limb.Blood.Volume, FixedPoint2.New(0.12f));
        var pool = limb.Blood.SplitSolution(amount);
        if (!Splatter.TryCreateSpray(uid, BloodStyle, limb.Color, pool, _random.Next(), out var spray))
            return;

        spray.Inherit = 1f;
        var height = held ? 0.3f : 0.1f;
        var land = spray.ToWorld(new Vector2(spray.NextFloat(-0.12f, 0.12f), held ? StandingGroundY : spray.NextFloat(-0.1f, 0.05f)));
        spray.Add(land, height, spray.Origin + land, FallTime(height), spray.Prob(0.6f) ? SplatterShape.Drop : SplatterShape.Drip);
        Splatter.Launch(spray);
    }

    private Solution TakeBlood(EntityUid uid, BloodstreamComponent blood, Entity<SolutionComponent> source, float amount, int drops)
    {
        var take = FixedPoint2.Min(FixedPoint2.New(MathF.Max(0f, amount)), source.Comp.Solution.Volume);
        var pool = take > FixedPoint2.Zero ? _solution.SplitSolution(source, take) : new Solution();

        var minimum = FixedPoint2.New(MinDropVolume * drops);
        if (pool.Volume < minimum
            && _solution.TryGetSolution(uid, blood.BloodSolutionName, out var bloodEnt, out var bloodSolution)
            && bloodEnt.Value.Owner != source.Owner)
        {
            var extra = FixedPoint2.Min(minimum - pool.Volume, bloodSolution.Volume);
            if (extra > FixedPoint2.Zero)
                pool.AddSolution(_solution.SplitSolution(bloodEnt.Value, extra), ProtoMan);
        }

        var now = Timing.CurTime;
        foreach (var reagent in pool.Contents)
        {
            if (reagent.Reagent.Data is not { } data)
                continue;

            foreach (var entry in data)
            {
                if (entry is DnaData dna)
                    dna.Freshness = now;
            }
        }

        return pool;
    }

    private void StainAttacker(EntityUid attacker, BloodstreamComponent blood, float damage)
    {
        damage *= VolumeFactor(blood);
        var weapon = _hands.GetActiveItem(attacker);
        if (weapon == null)
        {
            _stains.StainMob(attacker, Reference(blood), MathF.Min(damage * 0.06f, 2f), StainRegion.Hands);
            return;
        }

        if (HasComp<MeleeWeaponComponent>(weapon) && !HasComp<GunComponent>(weapon))
            _stains.Stain(weapon.Value, Reference(blood), MathF.Min(damage * 0.1f, 3f));
    }

    private static StainRegion SoakRegion(BodyPartType part)
    {
        return part switch
        {
            BodyPartType.Head => StainRegion.Head,
            BodyPartType.Hand => StainRegion.Hands,
            BodyPartType.Foot => StainRegion.Feet,
            _ => StainRegion.Body,
        };
    }

    private static Vector2? RecentHitDirection(BleedingSplatterComponent state, TimeSpan now)
    {
        if (now - state.LastHitTime > HitMemory || state.LastHitDirection == Vector2.Zero)
            return null;

        return state.LastHitDirection;
    }
}
