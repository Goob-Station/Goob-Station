// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Goobstation.Server.ContinuousBeam;
using Content.Goobstation.Shared.ContinuousBeam;
using Content.Goobstation.Shared.Power.PTL;
using Content.Server.Administration.Logs;
using Content.Server.Cargo.Systems;
using Content.Server.Flash;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared.Audio;
using Content.Shared.Cargo.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Radiation.Components;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Power.PTL;

public sealed partial class PTLSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private ContinuousBeamSystem _beam = default!;
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private FlashSystem _flash = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private EntityQuery<RadiationSourceComponent> _radQuery;
    private EntityQuery<StationBankAccountComponent> _bankQuery;
    private EntityQuery<ContinuousBeamComponent> _beamQuery;

    public override void Initialize()
    {
        base.Initialize();

        UpdatesAfter.Add(typeof(PowerNetSystem));

        _radQuery = GetEntityQuery<RadiationSourceComponent>();
        _bankQuery = GetEntityQuery<StationBankAccountComponent>();
        _beamQuery = GetEntityQuery<ContinuousBeamComponent>();

        SubscribeLocalEvent<PTLComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<PTLComponent, GotEmaggedEvent>(OnEmagged);

        InitializeUi();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<PTLComponent, PowerNetworkBatteryComponent, BatteryChargerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var ptl, out var netBattery, out var charger, out var xform))
        {
            UpdateInput((uid, ptl), netBattery, charger, frameTime);

            if (curTime < ptl.NextProcess)
                continue;

            ptl.NextProcess = curTime + ptl.ProcessInterval;
            Process((uid, ptl, xform));
        }
    }

    private void UpdateInput(Entity<PTLComponent> ent, PowerNetworkBatteryComponent netBattery, BatteryChargerComponent charger, float frameTime)
    {
        var ptl = ent.Comp;
        var battery = netBattery.NetworkBattery;

        if (battery.CurrentStorage > 0)
        {
            ptl.Charge = Math.Min(ptl.Capacity, ptl.Charge + battery.CurrentStorage);
            battery.CurrentStorage = 0;
        }

        var network = charger.Net?.NetworkNode;
        ptl.GridSurplus = network == null
            ? 0
            : Math.Max(0, network.LastCombinedSupply - network.LastCombinedLoad + battery.DesiredPower);

        var pulling = 0.0;
        if (ptl.InputEnabled && network != null && frameTime > 0)
        {
            var setpoint = ptl.InputNumber * ptl.InputUnit.Multiplier();
            var room = (ptl.Capacity - ptl.Charge) / frameTime;
            pulling = Math.Max(0, Math.Min(Math.Min(setpoint, ptl.GridSurplus), room));
        }

        ptl.InputPulling = pulling;
        ptl.Inputting = pulling > 0;
        netBattery.MaxChargeRate = (float) pulling;
        battery.Capacity = (float) Math.Max(pulling, 1);
    }

    private void Process(Entity<PTLComponent, TransformComponent> ent)
    {
        var (uid, ptl, xform) = ent;
        var dt = ptl.ProcessInterval.TotalSeconds;

        var wasFiring = ptl.Firing;
        var oldLevel = ptl.ChargeLevel;
        var oldInputActive = ptl.InputActive;

        var setpoint = Math.Max(ptl.MinimumOutput, ptl.OutputNumber * ptl.OutputUnit.Multiplier());
        _beamQuery.TryComp(uid, out var beam);
        var canFire = beam != null
                      && ptl.OutputEnabled
                      && xform.Anchored
                      && ptl.Charge >= ptl.MinimumOutput * dt;

        if (canFire && beam != null)
        {
            ptl.OutputLevel = Math.Min(ptl.Charge / dt, setpoint);
            ptl.Firing = true;

            beam.DamageMultiplier = (float) Math.Clamp(ptl.OutputLevel / ptl.BeamDamagePowerReference, 0, ptl.MaxBeamDamageMultiplier);
            _beam.SetLocalDirection((uid, beam), ptl.ReversedFiring ? new Vector2(0f, 1f) : new Vector2(0f, -1f));
            _beam.SetActive((uid, beam), true);

            ptl.Obstructed = true;
            if (_beam.TryTrace((uid, beam), null, out var trace))
            {
                ptl.Obstructed = trace.Blocker != null;
                FlashOnlookers((uid, ptl), trace.Start, trace.Direction, ptl.OutputLevel);
            }

            if (!ptl.Obstructed)
                SellPower((uid, ptl), ptl.OutputLevel * dt, dt);

            ptl.Charge = Math.Max(0, ptl.Charge - ptl.OutputLevel * dt);
        }
        else
        {
            ptl.OutputLevel = 0;
            ptl.Firing = false;
            ptl.Obstructed = false;
            _beam.SetActive(uid, false);

            if (wasFiring && ptl.OutputEnabled)
                _audio.PlayPvs(ptl.DepletedSound, uid);
        }

        UpdateRadiation((uid, ptl), ptl.Firing ? ptl.OutputLevel : 0);

        ptl.InputActive = ptl.Inputting;
        if (oldInputActive != ptl.InputActive)
            _ambient.SetAmbience(uid, ptl.InputActive);

        var displayOutput = ptl.Firing ? ptl.OutputLevel : setpoint;
        ptl.ChargeLevel = (int) Math.Clamp(Math.Ceiling(ptl.Charge / (displayOutput * ptl.ChargeDisplayTime.TotalSeconds) * 6), 0, 6);

        if (wasFiring != ptl.Firing
            || oldLevel != ptl.ChargeLevel
            || oldInputActive != ptl.InputActive)
            Dirty(uid, ptl);

        UpdateUi((uid, ptl));
    }

    private void SellPower(Entity<PTLComponent> ent, double joules, double dt)
    {
        var ptl = ent.Comp;
        if (joules <= 0 || dt <= 0)
            return;

        var power = joules / dt;
        var credits = ptl.MaxCreditsPerSecond * power / (power + ptl.CreditHalfPower) * dt;
        if (!double.IsFinite(credits) || credits <= 0)
            return;

        ptl.TotalEnergy += joules;
        ptl.TotalEarnings += credits;
        ptl.UnsentEarnings += credits;

        if (ptl.UnsentEarnings < ptl.PayoutThreshold)
            return;

        if (_station.GetOwningStation(ent.Owner) is not { } station
            || !_bankQuery.TryComp(station, out var bank))
            return;

        var payout = (int) Math.Floor(ptl.UnsentEarnings);
        _cargo.UpdateBankAccount((station, bank), payout, ptl.PayoutDistribution);
        ptl.UnsentEarnings -= payout;
    }

    private void OnExamine(Entity<PTLComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(PTLComponent)))
        {
            args.PushMarkup(Loc.GetString("ptl-examine-status",
                ("input", Loc.GetString(ent.Comp.InputEnabled ? "ptl-enabled" : "ptl-disabled")),
                ("output", Loc.GetString(ent.Comp.Firing ? "ptl-firing" : "ptl-idle"))));
            args.PushMarkup(Loc.GetString("ptl-examine-charge", ("charge", ent.Comp.Charge)));
            args.PushMarkup(Loc.GetString("ptl-examine-earnings",
                ("unsent", (int) ent.Comp.UnsentEarnings),
                ("total", (int) ent.Comp.TotalEarnings),
                ("energy", ent.Comp.TotalEnergy)));
        }
    }

    private void OnEmagged(Entity<PTLComponent> ent, ref GotEmaggedEvent args)
    {
        if (!_emag.CompareFlag(args.Type, EmagType.Interaction)
            || _emag.CheckFlag(ent, EmagType.Interaction)
            || ent.Comp.ReversedFiring)
            return;

        ent.Comp.ReversedFiring = true;
        Dirty(ent);
        args.Handled = true;
    }
}
