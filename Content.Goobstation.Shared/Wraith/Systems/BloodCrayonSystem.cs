using Content.Goobstation.Shared.Wraith.Components;
using Content.Goobstation.Shared.Wraith.Events;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Whitelist;

namespace Content.Goobstation.Shared.Wraith.Systems;
public sealed partial class BloodCrayonSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;

    private static readonly EntityWhitelist CrayonWhitelist = new()
    {
        Components = ["BloodCrayon"]
    };

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BloodWritingComponent, BloodWritingEvent>(OnBloodWritingAction);
    }

    private void OnBloodWritingAction(Entity<BloodWritingComponent> ent, ref BloodWritingEvent args)
    {
        if (args.Handled)
            return;

        if (ent.Comp.BloodCrayon == null)
        {
            _hands.AddHand(ent.Owner, ent.Comp.HandName, HandLocation.Middle,
                emptyRepresentative: ent.Comp.BloodCrayonEntId, whitelist: CrayonWhitelist);

            var crayon = PredictedSpawnAtPosition(ent.Comp.BloodCrayonEntId, Transform(ent.Owner).Coordinates);
            _hands.TryForcePickup(ent.Owner, crayon, ent.Comp.HandName, false);

            ent.Comp.BloodCrayon = crayon;
        }
        else
        {
            _hands.RemoveHand(ent.Owner, ent.Comp.HandName);
            QueueDel(ent.Comp.BloodCrayon);
            ent.Comp.BloodCrayon = null;
        }
        Dirty(ent);

        args.Handled = true;
    }
}
