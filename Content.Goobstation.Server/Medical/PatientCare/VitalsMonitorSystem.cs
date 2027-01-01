using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Medical.PatientCare;
using Content.Shared.Buckle.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.PatientCare;

public sealed partial class VitalsMonitorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private PatientLineSystem _line = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var query = EntityQueryEnumerator<VitalsMonitorComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            var patient = GetPatient(uid);
            _appearance.SetData(uid, PatientLineVisuals.Screen, _line.GetScreen(patient));

            if (comp.Patient == patient)
                continue;

            comp.Patient = patient;
            Dirty(uid, comp);
        }
    }

    private EntityUid? GetPatient(EntityUid uid)
    {
        if (!_container.TryGetContainingContainer((uid, null, null), out var container))
            return CompOrNull<PatientLineComponent>(uid)?.Patient;

        if (!HasComp<RollerBedMountComponent>(container.Owner) || !TryComp<StrapComponent>(container.Owner, out var strap))
            return null;

        foreach (var buckled in strap.BuckledEntities)
        {
            if (HasComp<HeartRateComponent>(buckled))
                return buckled;
        }

        return null;
    }

    private Entity<VitalsMonitorComponent>? GetMounted(Entity<RollerBedMountComponent> bed)
    {
        return _slots.GetItemOrNull(bed, bed.Comp.MonitorSlot) is { } item && TryComp<VitalsMonitorComponent>(item, out var comp)
            ? new Entity<VitalsMonitorComponent>(item, comp)
            : null;
    }

    private string GetReading(VitalsMonitorComponent comp)
    {
        if (!TryComp<HeartRateComponent>(comp.Patient, out var heart))
            return Loc.GetString("vitals-monitor-no-patient");

        var rhythm = heart.Rhythm switch
        {
            HeartRhythm.Stopped => "heart-rhythm-stopped",
            HeartRhythm.Racing => "heart-rhythm-racing",
            _ => "heart-rhythm-steady",
        };

        return Loc.GetString("vitals-monitor-reading", ("rate", heart.Rate), ("rhythm", Loc.GetString(rhythm)));
    }

    private Verb GetMuteVerb(Entity<VitalsMonitorComponent> ent, EntityUid source, EntityUid user)
    {
        return new Verb
        {
            Text = Loc.GetString(ent.Comp.Muted ? "vitals-monitor-verb-unmute" : "vitals-monitor-verb-mute"),
            Act = () =>
            {
                ent.Comp.Muted = !ent.Comp.Muted;
                Dirty(ent);
                _popup.PopupEntity(Loc.GetString(ent.Comp.Muted ? "vitals-monitor-muted" : "vitals-monitor-unmuted"), source, user);
            },
        };
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<VitalsMonitorComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(GetReading(ent.Comp));
    }

    [SubscribeLocalEvent]
    private void OnBedExamined(Entity<RollerBedMountComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange && GetMounted(ent) is { } monitor)
            args.PushMarkup(GetReading(monitor.Comp));
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<VitalsMonitorComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (args.CanAccess && args.CanInteract)
            args.Verbs.Add(GetMuteVerb(ent, ent, args.User));
    }

    [SubscribeLocalEvent]
    private void OnGetBedVerbs(Entity<RollerBedMountComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (args.CanAccess && args.CanInteract && GetMounted(ent) is { } monitor)
            args.Verbs.Add(GetMuteVerb(monitor, ent, args.User));
    }
}
