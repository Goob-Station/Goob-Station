using Content.Goobstation.Common.Medical;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared._Shitmed.Medical.Surgery.Consciousness.Components;
using Content.Shared.Bed.Sleep;
using Content.Shared.Damage.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Heart;

public sealed partial class SoftCritUpdateSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(0.5);
    private const float SoftCritFraction = 0.5f;

    private readonly List<(EntityUid Uid, bool Soft)> _changes = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _changes.Clear();
        var query = EntityQueryEnumerator<ConsciousnessComponent, MobStateComponent, DamageableComponent>();
        while (query.MoveNext(out var uid, out _, out var mobState, out var damageable))
        {
            var soft = _mobState.IsCritical(uid, mobState) && IsSoft(uid, damageable);
            if (soft != HasComp<SoftCritComponent>(uid))
                _changes.Add((uid, soft));
        }

        foreach (var (uid, soft) in _changes)
        {
            if (soft)
                AddComp<SoftCritComponent>(uid);
            else
                RemComp<SoftCritComponent>(uid);
        }
    }

    private bool IsSoft(EntityUid uid, DamageableComponent damageable)
    {
        if (HasComp<SleepingComponent>(uid)
            || HasComp<CardiacArrestComponent>(uid)
            || !_threshold.TryGetThresholdForState(uid, MobState.Critical, out var crit)
            || !_threshold.TryGetThresholdForState(uid, MobState.Dead, out var dead))
            return false;

        var limit = crit.Value + (dead.Value - crit.Value) * SoftCritFraction;
        return _threshold.CheckVitalDamage(uid, damageable) < limit;
    }
}
