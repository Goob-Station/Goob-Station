using Content.Goobstation.Common.Body.Components;
using Content.Goobstation.Shared.Body;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Splatter;
using Content.Shared._Shitmed.Body.Components;
using Content.Shared._Shitmed.Body.Organ;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared.Alert;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Components;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Systems;
using Content.Shared.Damage.Components;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Heart;

public sealed partial class HeartRateSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private CritHeartbeatRhythmSystem _rhythm = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    private static readonly ProtoId<AlertPrototype> RacingAlert = "RacingHeart";
    private static readonly ProtoId<AlertPrototype> StoppedAlert = "CardiacArrest";

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan GraceTime = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan RelapseInterval = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan WarningInterval = TimeSpan.FromSeconds(8);

    private const float DriftFraction = 0.1f;
    private const float MaxDrift = 3f;
    private const float RacingFraction = 0.9f;
    private const float RestartRate = 30f;
    private const float CritRate = 35f;
    private const float SprintRate = 25f;
    private const float SleepRate = -12f;
    private const float BloodLossRate = 50f;
    private const float BloodLossStart = 0.9f;
    private const float BloodLossRange = 0.4f;
    private const float RelapseChance = 0.15f;
    private const float ShockDecay = 2f;
    private const float UnstableShock = 45f;
    private const float StopShock = 90f;
    private const int DirtyThreshold = 3;

    private readonly List<Entity<HeartRateComponent, MobStateComponent>> _hearts = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _hearts.Clear();
        var query = EntityQueryEnumerator<HeartRateComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var heart, out var mobState))
        {
            _hearts.Add((uid, heart, mobState));
        }

        foreach (var ent in _hearts)
        {
            UpdateHeart((ent.Owner, ent.Comp1), ent.Comp2);
        }
    }

    private void UpdateHeart(Entity<HeartRateComponent> ent, MobStateComponent mobState)
    {
        var comp = ent.Comp;
        if (_mobState.IsDead(ent, mobState))
        {
            comp.Unstable = false;
            comp.ShockLoad = 0f;
            RemComp<CardiacArrestComponent>(ent);
            RemComp<WeakHeartComponent>(ent);
            SetRhythm(ent, 0f, HeartRhythm.Stopped);
            return;
        }

        if (!TryComp<HeartComponent>(comp.Heart, out var organ) || HasComp<CardiacArrestComponent>(ent))
        {
            SetRhythm(ent, 0f, HeartRhythm.Stopped);
            return;
        }

        var seconds = (float) UpdateInterval.TotalSeconds;
        comp.ShockLoad = MathF.Max(0f, comp.ShockLoad - ShockDecay * seconds);

        if (HasComp<LifeSupportedComponent>(ent))
            comp.Unstable = false;
        else
            TryRelapse(ent);

        UpdateRecovery(ent);

        if (comp.Unstable && comp.ExactRate < organ.DangerRate)
            comp.Unstable = false;

        if (comp.Unstable)
        {
            comp.ExactRate += organ.RunawayPerSecond * seconds;
            WarnRacing(ent);
        }
        else
        {
            var rateEv = new GetHeartRateEvent(GetTargetRate(ent, organ, mobState));
            RaiseLocalEvent(ent, ref rateEv);
            var drift = (rateEv.Rate - comp.ExactRate) * DriftFraction;
            comp.ExactRate += Math.Clamp(drift, -MaxDrift, MaxDrift) * seconds;
        }

        if (comp.ExactRate >= organ.StopRate && TryStopHeart(ent))
            return;

        RefreshRhythm(ent, organ);
    }

    private void TryRelapse(Entity<HeartRateComponent> ent)
    {
        if (_timing.CurTime < ent.Comp.NextRelapse)
            return;

        ent.Comp.NextRelapse = _timing.CurTime + RelapseInterval;
        if (IsHeartDamaged(ent.Comp) && _random.Prob(RelapseChance))
            Destabilize(ent);
    }

    private void WarnRacing(Entity<HeartRateComponent> ent)
    {
        if (_timing.CurTime < ent.Comp.NextWarning)
            return;

        ent.Comp.NextWarning = _timing.CurTime + WarningInterval;
        _popup.PopupEntity(Loc.GetString("heart-rate-racing"), ent, ent, PopupType.MediumCaution);
    }

    private float GetTargetRate(EntityUid uid, HeartComponent organ, MobStateComponent mobState)
    {
        var bloodLoss = HasComp<BloodstreamComponent>(uid)
            ? Math.Clamp((BloodLossStart - _bloodstream.GetBloodLevel(uid)) / BloodLossRange, 0f, 1f)
            : 0f;
        var target = organ.RestingRate + bloodLoss * BloodLossRate;

        if (_mobState.IsCritical(uid, mobState))
            return MathHelper.Lerp(target, CritRate, _rhythm.GetDecline(uid));

        if (HasComp<SleepingComponent>(uid))
            return target + SleepRate;

        return TryComp<InputMoverComponent>(uid, out var mover) && mover.HasDirectionalMovement && mover.Sprinting
            ? target + SprintRate
            : target;
    }

    private void RefreshRhythm(Entity<HeartRateComponent> ent, HeartComponent organ)
    {
        var racing = ent.Comp.Unstable || ent.Comp.ExactRate >= organ.DangerRate * RacingFraction;
        SetRhythm(ent, ent.Comp.ExactRate, racing ? HeartRhythm.Racing : HeartRhythm.Steady);
    }

    private void SetRhythm(Entity<HeartRateComponent> ent, float exact, HeartRhythm rhythm)
    {
        var rate = (int) MathF.Round(exact);
        var changed = ent.Comp.Rhythm != rhythm;
        if (!changed && Math.Abs(ent.Comp.Rate - rate) < DirtyThreshold)
            return;

        ent.Comp.Rate = rate;
        ent.Comp.Rhythm = rhythm;
        Dirty(ent);

        if (!changed)
            return;

        if (rhythm == HeartRhythm.Racing)
            _alerts.ShowAlert(ent.Owner, RacingAlert);
        else
            _alerts.ClearAlert(ent.Owner, RacingAlert);
    }

    public bool IsHeartDamaged(HeartRateComponent comp)
    {
        return TryComp<OrganComponent>(comp.Heart, out var organ) && organ.OrganSeverity != OrganSeverity.Normal;
    }

    private bool IsImmune(EntityUid uid)
    {
        return HasComp<GodmodeComponent>(uid)
            || HasComp<BreathingImmunityComponent>(uid)
            || HasComp<SpecialBreathingImmunityComponent>(uid);
    }

    public bool Destabilize(Entity<HeartRateComponent> ent, bool ignoreGrace = false)
    {
        if (ent.Comp.Unstable
            || !ignoreGrace && _timing.CurTime < ent.Comp.GraceEnd
            || IsImmune(ent)
            || _mobState.IsDead(ent)
            || HasComp<CardiacArrestComponent>(ent)
            || !TryComp<HeartComponent>(ent.Comp.Heart, out var organ))
            return false;

        ent.Comp.Unstable = true;
        ent.Comp.ExactRate = MathF.Max(ent.Comp.ExactRate, organ.DangerRate);
        RefreshRhythm(ent, organ);
        return true;
    }

    public bool TryStopHeart(Entity<HeartRateComponent> ent, bool ignoreGrace = false)
    {
        if (_mobState.IsDead(ent)
            || HasComp<CardiacArrestComponent>(ent)
            || !TryComp<HeartComponent>(ent.Comp.Heart, out var organ))
            return false;

        if (IsImmune(ent) || !ignoreGrace && _timing.CurTime < ent.Comp.GraceEnd)
        {
            ent.Comp.Unstable = false;
            ent.Comp.ExactRate = MathF.Min(ent.Comp.ExactRate, organ.DangerRate);
            return false;
        }

        EnsureComp<CardiacArrestComponent>(ent);
        ent.Comp.Unstable = false;
        ent.Comp.ShockLoad = 0f;
        ent.Comp.ExactRate = 0f;
        SetRhythm(ent, 0f, HeartRhythm.Stopped);
        _alerts.ShowAlert(ent.Owner, StoppedAlert);
        _popup.PopupEntity(Loc.GetString("cardiac-arrest-self"), ent, ent, PopupType.LargeCaution);
        return true;
    }

    public void RestartHeart(Entity<HeartRateComponent> ent, bool weaken = true)
    {
        if (!TryComp<HeartComponent>(ent.Comp.Heart, out var organ))
            return;

        RemComp<CardiacArrestComponent>(ent);
        ent.Comp.Unstable = false;
        ent.Comp.ShockLoad = 0f;
        ent.Comp.ExactRate = organ.RestingRate + RestartRate;
        ent.Comp.GraceEnd = _timing.CurTime + GraceTime;
        RefreshRhythm(ent, organ);

        if (weaken)
            WeakenHeart(ent);
    }

    public void CalmHeart(Entity<HeartRateComponent> ent)
    {
        if (!TryComp<HeartComponent>(ent.Comp.Heart, out var organ))
            return;

        ent.Comp.Unstable = false;
        ent.Comp.ShockLoad = 0f;
        ent.Comp.ExactRate = MathF.Min(ent.Comp.ExactRate, organ.RestingRate + RestartRate);
        RefreshRhythm(ent, organ);
    }

    public void AdjustRate(Entity<HeartRateComponent> ent, float amount, float? cap, float? floor)
    {
        if (_mobState.IsDead(ent)
            || HasComp<CardiacArrestComponent>(ent)
            || amount > 0f && ent.Comp.Unstable
            || !TryComp<HeartComponent>(ent.Comp.Heart, out var organ))
            return;

        var rate = ent.Comp.ExactRate;
        if (amount > 0f && HasComp<WeakHeartComponent>(ent))
            amount *= WeakStimulantMultiplier;

        if (amount > 0f)
            rate = cap is { } max ? MathF.Max(rate, MathF.Min(rate + amount, max)) : rate + amount;
        else
            rate = floor is { } min ? MathF.Min(rate, MathF.Max(rate + amount, min)) : rate + amount;

        ent.Comp.ExactRate = MathF.Max(rate, 0f);
        if (ent.Comp.ExactRate >= organ.DangerRate && !ent.Comp.Unstable)
        {
            if (!Destabilize(ent))
                ent.Comp.ExactRate = MathF.Min(ent.Comp.ExactRate, organ.DangerRate - 1f);
        }

        RefreshRhythm(ent, organ);
    }

    [SubscribeLocalEvent]
    private void OnArrestShutdown(Entity<CardiacArrestComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            _alerts.ClearAlert(ent.Owner, StoppedAlert);
    }

    private void PopupHeart(EntityUid uid, string key, PopupType type = PopupType.Medium)
    {
        _popup.PopupEntity(Loc.GetString(key, ("target", Identity.Entity(uid, EntityManager))), uid, type);
    }
}
