using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared.DragDrop;

namespace Content.Goobstation.Shared.Medical.PatientCare;

public abstract partial class SharedPatientLineSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnCanDrag(Entity<PatientLineComponent> ent, ref CanDragEvent args)
    {
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnCanDropOnto(Entity<PatientLineComponent> ent, ref CanDropDraggedEvent args)
    {
        if (!HasComp<HeartRateComponent>(args.Target))
            return;

        args.CanDrop = true;
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnDroppedOnto(Entity<PatientLineComponent> ent, ref DragDropDraggedEvent args)
    {
        if (args.Handled || !HasComp<HeartRateComponent>(args.Target))
            return;

        args.Handled = true;
        Connect(ent, args.Target, args.User);
    }

    [SubscribeLocalEvent]
    private void OnCanReceive(Entity<PatientLineComponent> ent, ref CanDropTargetEvent args)
    {
        if (!HasComp<HeartRateComponent>(args.Dragged))
            return;

        args.CanDrop = true;
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnReceived(Entity<PatientLineComponent> ent, ref DragDropTargetEvent args)
    {
        if (args.Handled || !HasComp<HeartRateComponent>(args.Dragged))
            return;

        args.Handled = true;
        Connect(ent, args.Dragged, args.User);
    }

    protected virtual void Connect(Entity<PatientLineComponent> ent, EntityUid patient, EntityUid user)
    {
    }
}
