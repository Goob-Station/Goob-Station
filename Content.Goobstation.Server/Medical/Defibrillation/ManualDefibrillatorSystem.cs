using Content.Goobstation.Shared.Medical.Defibrillation;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared.Interaction;
using Robust.Server.GameObjects;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Defibrillation;

public sealed partial class ManualDefibrillatorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var query = EntityQueryEnumerator<ManualDefibrillatorComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Patient is not { } patient)
                continue;

            if (TerminatingOrDeleted(patient)
                || !_transform.InRange(Transform(uid).Coordinates, Transform(patient).Coordinates, comp.LeadRange))
                SetPatient((uid, comp), null);
        }
    }

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<ManualDefibrillatorComponent> ent, ref AfterInteractEvent args)
    {
        if (!args.CanReach || args.Target is not { } target || !HasComp<HeartRateComponent>(target))
            return;

        SetPatient(ent, target);
        _ui.TryOpenUi(ent.Owner, ManualDefibrillatorUiKey.Key, args.User);
    }

    [SubscribeLocalEvent]
    private void OnSetPower(Entity<ManualDefibrillatorComponent> ent, ref SetDefibrillatorPowerMessage args)
    {
        if (!Enum.IsDefined(args.Power) || ent.Comp.Power == args.Power)
            return;

        ent.Comp.Power = args.Power;
        Dirty(ent);
    }

    private void SetPatient(Entity<ManualDefibrillatorComponent> ent, EntityUid? patient)
    {
        if (ent.Comp.Patient == patient)
            return;

        ent.Comp.Patient = patient;
        Dirty(ent);
    }
}
