using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared.Alert;
using Content.Shared.Buckle.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Goobstation.Server.Medical.Heart;

public sealed partial class HeartRateSystem
{
    [Dependency] private StandingStateSystem _standing = default!;

    private static readonly ProtoId<AlertPrototype> WeakHeartAlert = "WeakHeart";

    private const float RestMultiplier = 3f;
    private const float StrainRecovery = 2f;
    private const float StrainWarning = 10f;
    private const float StrainLimit = 20f;
    private const float StrainChance = 0.12f;
    private const float WeakStimulantMultiplier = 1.5f;

    private void WeakenHeart(EntityUid uid)
    {
        RemComp<WeakHeartComponent>(uid);
        AddComp<WeakHeartComponent>(uid);
        _alerts.ShowAlert(uid, WeakHeartAlert);
    }

    private void UpdateRecovery(Entity<HeartRateComponent> ent)
    {
        if (!TryComp<WeakHeartComponent>(ent, out var weak))
            return;

        var resting = _standing.IsDown(ent.Owner) && CompOrNull<BuckleComponent>(ent)?.Buckled == true;
        weak.Remaining -= UpdateInterval * (resting ? RestMultiplier : 1f);
        if (weak.Remaining <= TimeSpan.Zero)
        {
            RemComp<WeakHeartComponent>(ent);
            _popup.PopupEntity(Loc.GetString("weak-heart-recovered"), ent, ent);
            return;
        }

        var seconds = (float) UpdateInterval.TotalSeconds;
        if (HasComp<LifeSupportedComponent>(ent) || !IsRunning(ent))
        {
            weak.Strain = MathF.Max(0f, weak.Strain - StrainRecovery * seconds);
            return;
        }

        weak.Strain += seconds;
        if (weak.Strain >= StrainWarning && _timing.CurTime >= ent.Comp.NextWarning)
        {
            ent.Comp.NextWarning = _timing.CurTime + WarningInterval;
            _popup.PopupEntity(Loc.GetString("weak-heart-strained"), ent, ent, PopupType.MediumCaution);
        }

        if (weak.Strain < StrainLimit || !_random.Prob(StrainChance))
            return;

        weak.Strain = 0f;
        Destabilize(ent, true);
    }

    private bool IsRunning(EntityUid uid)
    {
        return TryComp<InputMoverComponent>(uid, out var mover)
            && mover.HasDirectionalMovement
            && mover.Sprinting
            && !_standing.IsDown(uid)
            && CompOrNull<BuckleComponent>(uid)?.Buckled != true;
    }

    [SubscribeLocalEvent]
    private void OnWeakHeartShutdown(Entity<WeakHeartComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            _alerts.ClearAlert(ent.Owner, WeakHeartAlert);
    }
}
