using Content.Shared.Emag.Systems;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Storage.Components;

namespace Content.Goobstation.Shared.Washing;

public sealed partial class WashingMachineInsertSystem : EntitySystem
{
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private SharedItemSystem _item = default!;

    [SubscribeLocalEvent]
    private void OnInsertAttempt(Entity<WashingMachineComponent> ent, ref EntityStorageInsertedIntoAttemptEvent args)
    {
        if (!HasComp<MobStateComponent>(args.ItemToInsert) || _emag.CheckFlag(ent, EmagType.Interaction))
            return;

        if (!TryComp<ItemComponent>(args.ItemToInsert, out var item)
            || _item.GetSizePrototype(item.Size) > _item.GetSizePrototype(ent.Comp.MaxMobSize))
            args.Cancelled = true;
    }
}
