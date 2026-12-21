using Content.Goobstation.Shared.ContinuousBeam;
using Content.Server.Administration.Logs;
using Content.Server.Effects;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Mobs.Components;
using Robust.Shared.Player;

namespace Content.Goobstation.Server.ContinuousBeam;

public sealed partial class ContinuousBeamSystem : SharedContinuousBeamSystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ColorFlashEffectSystem _color = default!;

    private readonly List<EntityUid> _penetrated = new();
    private readonly List<EntityUid> _damaged = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = Timing.CurTime;
        var query = EntityQueryEnumerator<ContinuousBeamComponent>();
        while (query.MoveNext(out var uid, out var beam))
        {
            if (!beam.Active || curTime < beam.NextTick)
                continue;

            beam.NextTick = curTime + beam.TickInterval;
            Tick((uid, beam));
        }
    }

    private void Tick(Entity<ContinuousBeamComponent> ent)
    {
        var beam = ent.Comp;
        _penetrated.Clear();

        if (!TryTrace(ent, _penetrated, out var trace))
        {
            beam.Length = 0f;
            beam.Obstructed = false;
            beam.Blocker = null;
            return;
        }

        beam.Length = trace.Length;
        beam.Obstructed = trace.Blocker != null;
        beam.Blocker = trace.Blocker;

        var origin = beam.Shooter ?? ent.Owner;
        var damage = beam.Damage * (beam.DamageMultiplier * (float) beam.TickInterval.TotalSeconds);
        if (trace.Blocker is { } blocker)
            _penetrated.Add(blocker);

        _damaged.Clear();
        foreach (var hit in _penetrated)
        {
            if (_damageable.TryChangeDamage(hit, damage, origin: origin, canMiss: false))
                _damaged.Add(hit);

            if (!beam.Victims.Contains(hit) && HasComp<MobStateComponent>(hit))
            {
                _adminLog.Add(LogType.HitScanHit,
                    LogImpact.Medium,
                    $"{ToPrettyString(hit):target} was hit by the continuous beam of {ToPrettyString(ent.Owner):entity} fired by {ToPrettyString(origin):user}");
            }
        }

        if (beam.HitColor is { } hitColor && _damaged.Count > 0)
            _color.RaiseEffect(hitColor, new List<EntityUid>(_damaged), Filter.Pvs(_damaged[0], entityManager: EntityManager));

        beam.Victims.Clear();
        foreach (var hit in _penetrated)
        {
            beam.Victims.Add(hit);
        }

        var ev = new ContinuousBeamTickEvent(trace);
        RaiseLocalEvent(ent, ref ev);
    }
}
