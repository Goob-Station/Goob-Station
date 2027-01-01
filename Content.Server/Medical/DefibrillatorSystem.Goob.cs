using Content.Goobstation.Shared.Medical.Defibrillation;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared.Mobs.Components;

namespace Content.Server.Medical;

public sealed partial class DefibrillatorSystem
{
    private bool HasTreatableRhythm(EntityUid target)
    {
        return TryComp<HeartRateComponent>(target, out var heart) && heart.Rhythm != HeartRhythm.Steady;
    }

    private bool IsTooWeakToRevive(EntityUid defib, EntityUid target, MobStateComponent mob)
    {
        return _mobState.IsDead(target, mob)
            && TryComp<ManualDefibrillatorComponent>(defib, out var manual)
            && manual.Power == DefibrillatorPower.Low;
    }
}
