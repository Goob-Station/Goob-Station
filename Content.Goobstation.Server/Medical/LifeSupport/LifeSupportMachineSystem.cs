using Content.Goobstation.Server.Medical.PatientCare;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Medical.LifeSupport;
using Content.Goobstation.Shared.Medical.PatientCare;
using Content.Shared.Item.ItemToggle;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.LifeSupport;

public sealed partial class LifeSupportMachineSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private PatientLineSystem _line = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private readonly List<Entity<LifeSupportMachineComponent, PatientLineComponent>> _machines = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _machines.Clear();
        var query = EntityQueryEnumerator<LifeSupportMachineComponent, PatientLineComponent>();
        while (query.MoveNext(out var uid, out var comp, out var line))
        {
            _machines.Add((uid, comp, line));
        }

        foreach (var ent in _machines)
        {
            UpdateMachine(ent, ent.Comp2.Patient);
        }
    }

    private void UpdateMachine(EntityUid uid, EntityUid? patient)
    {
        var active = _toggle.IsActivated(uid);
        if (patient is { } target)
            SetSupported(uid, target, active);

        _appearance.SetData(uid, PatientLineVisuals.Screen, active ? _line.GetScreen(patient) : PatientScreen.Off);
    }

    private void SetSupported(EntityUid uid, EntityUid patient, bool supported)
    {
        if (TerminatingOrDeleted(patient))
            return;

        if (supported)
            EnsureComp<LifeSupportedComponent>(patient).Machine = uid;
        else if (TryComp<LifeSupportedComponent>(patient, out var comp) && comp.Machine == uid)
            RemComp<LifeSupportedComponent>(patient);
    }

    [SubscribeLocalEvent]
    private void OnConnected(Entity<LifeSupportMachineComponent> ent, ref PatientConnectedEvent args)
    {
        UpdateMachine(ent, args.Patient);
    }

    [SubscribeLocalEvent]
    private void OnDisconnected(Entity<LifeSupportMachineComponent> ent, ref PatientDisconnectedEvent args)
    {
        SetSupported(ent, args.Patient, false);
    }
}
