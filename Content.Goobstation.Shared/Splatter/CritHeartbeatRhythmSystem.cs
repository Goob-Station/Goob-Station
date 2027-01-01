using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared.Damage.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Splatter;

public sealed partial class CritHeartbeatRhythmSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;

    private const float StepSeconds = 0.4f;
    private const float FastSteps = 2f;
    private const float SlowSteps = 5f;
    private const int RateStep = 20;

    public bool HasPulse(EntityUid uid)
    {
        return !TryComp(uid, out HeartRateComponent? heart) || heart.Rhythm != HeartRhythm.Stopped;
    }

    public bool IsBeat(EntityUid uid, uint tick)
    {
        if (!HasPulse(uid))
            return false;

        var phase = (uint) GetNetEntity(uid).Id * StepTicks();
        return (tick + phase) % GetPeriod(uid) == 0;
    }

    public uint GetPeriod(EntityUid uid)
    {
        if (TryComp(uid, out HeartRateComponent? heart))
        {
            var rate = Math.Max(1, (int) MathF.Round(heart.Rate / (float) RateStep)) * RateStep;
            return Math.Max(1u, (uint) MathF.Round(60f / rate / (float) _timing.TickPeriod.TotalSeconds));
        }

        return StepTicks() * (uint) MathF.Round(MathHelper.Lerp(FastSteps, SlowSteps, GetDecline(uid)));
    }

    public float GetDecline(EntityUid uid)
    {
        if (!TryComp(uid, out DamageableComponent? damageable)
            || !_threshold.TryGetThresholdForState(uid, MobState.Critical, out var crit)
            || !_threshold.TryGetDeadThreshold(uid, out var dead)
            || dead <= crit)
            return 0f;

        return Math.Clamp(((damageable.TotalDamage - crit.Value) / (dead.Value - crit.Value)).Float(), 0f, 1f);
    }

    private uint StepTicks()
    {
        return Math.Max(1u, (uint) MathF.Round(StepSeconds / (float) _timing.TickPeriod.TotalSeconds));
    }
}
