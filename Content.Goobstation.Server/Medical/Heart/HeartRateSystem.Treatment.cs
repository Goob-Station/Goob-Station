using Content.Goobstation.Shared.Medical.Defibrillation;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared.Electrocution;
using Content.Shared.FixedPoint;
using Content.Shared.Medical;
using Content.Shared.Mobs;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Robust.Shared.Random;

namespace Content.Goobstation.Server.Medical.Heart;

public sealed partial class HeartRateSystem
{
    private static readonly TimeSpan CprSustainTime = TimeSpan.FromSeconds(8);
    private static readonly FixedPoint2 HighPowerDamage = 5;

    private const string HighPowerModifier = "HighPowerShock";
    private const float CprRestartChance = 0.12f;
    private const float DamagedCprRestartChance = 0.05f;
    private const float DamagedRestartChance = 0.5f;
    private const float StandardStopChance = 0.35f;
    private const float HighStopChance = 0.65f;
    private const float StandardUpsetChance = 0.1f;
    private const float HighUpsetChance = 0.35f;

    [SubscribeLocalEvent]
    private void OnElectrocuted(Entity<HeartRateComponent> ent, ref ElectrocutedEvent args)
    {
        if (ent.Comp.DefibbedAt == _timing.CurTime || args.ShockDamage is not { } damage)
            return;

        ent.Comp.ShockLoad += damage * args.SiemensCoefficient;

        if (ent.Comp.ShockLoad >= StopShock)
            TryStopHeart(ent);
        else if (ent.Comp.ShockLoad >= UnstableShock)
            Destabilize(ent);
    }

    [SubscribeLocalEvent]
    private void OnBeforeDefib(Entity<HeartRateComponent> ent, ref TargetBeforeDefibrillatorZapsEvent args)
    {
        ent.Comp.DefibbedAt = _timing.CurTime;
    }

    [SubscribeLocalEvent]
    private void OnCpr(Entity<HeartRateComponent> ent, ref CprPerformedEvent args)
    {
        if (!TryComp<CardiacArrestComponent>(ent, out var arrest))
            return;

        arrest.SustainedUntil = _timing.CurTime + CprSustainTime;

        var chance = IsHeartDamaged(ent.Comp) ? DamagedCprRestartChance : CprRestartChance;
        if (!_random.Prob(chance))
            return;

        RestartHeart(ent);
        PopupHeart(ent, "cardiac-arrest-restarted");
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<HeartRateComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.OldMobState == MobState.Dead && args.NewMobState != MobState.Dead)
            RestartHeart(ent, ent.Comp.DefibbedAt == _timing.CurTime);
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<HeartRateComponent> ent, ref RejuvenateEvent args)
    {
        RestartHeart(ent, false);
        RemComp<WeakHeartComponent>(ent);
    }

    [SubscribeLocalEvent]
    private void OnDefibrillated(Entity<HeartRateComponent> ent, ref TargetDefibrillatedEvent args)
    {
        if (_mobState.IsDead(ent))
            return;

        var manual = CompOrNull<ManualDefibrillatorComponent>(args.Defibrillator.Owner);
        var power = manual?.Power
            ?? (ent.Comp.Rhythm == HeartRhythm.Racing ? DefibrillatorPower.Low : DefibrillatorPower.Standard);

        if (HasComp<CardiacArrestComponent>(ent))
            ShockStopped(ent, power);
        else if (ent.Comp.Rhythm == HeartRhythm.Racing)
            ShockRacing(ent, power);
        else if (manual != null)
            ShockSteady(ent, power);

        if (power == DefibrillatorPower.High)
            DamageHeart(ent);
    }

    private void ShockStopped(Entity<HeartRateComponent> ent, DefibrillatorPower power)
    {
        if (power == DefibrillatorPower.Low
            || power == DefibrillatorPower.Standard && IsHeartDamaged(ent.Comp) && !_random.Prob(DamagedRestartChance))
        {
            PopupHeart(ent, "cardiac-arrest-shock-failed", PopupType.MediumCaution);
            return;
        }

        RestartHeart(ent);
        PopupHeart(ent, "cardiac-arrest-restarted");
    }

    private void ShockRacing(Entity<HeartRateComponent> ent, DefibrillatorPower power)
    {
        var stopChance = power switch
        {
            DefibrillatorPower.Standard => StandardStopChance,
            DefibrillatorPower.High => HighStopChance,
            _ => 0f,
        };

        if (_random.Prob(stopChance) && TryStopHeart(ent, true))
        {
            PopupHeart(ent, "cardiac-arrest-caused", PopupType.LargeCaution);
            return;
        }

        CalmHeart(ent);
        PopupHeart(ent, "heart-rate-calmed");
    }

    private void ShockSteady(Entity<HeartRateComponent> ent, DefibrillatorPower power)
    {
        var chance = power switch
        {
            DefibrillatorPower.Standard => StandardUpsetChance,
            DefibrillatorPower.High => HighUpsetChance,
            _ => 0f,
        };

        if (_random.Prob(chance))
            Destabilize(ent);
    }

    private void DamageHeart(Entity<HeartRateComponent> ent)
    {
        if (ent.Comp.Heart is not { } heart)
            return;

        if (!_trauma.TryChangeOrganDamageModifier(heart, HighPowerDamage, heart, HighPowerModifier))
            _trauma.TryCreateOrganDamageModifier(heart, HighPowerDamage, heart, HighPowerModifier);
    }
}
