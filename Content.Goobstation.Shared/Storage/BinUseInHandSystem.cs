using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;

namespace Content.Goobstation.Shared.Storage;

public sealed partial class BinUseInHandSystem : EntitySystem
{
    [Dependency] private BinSystem _bin = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    [SubscribeLocalEvent]
    private void OnUseInHand(Entity<BinUseInHandComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !TryComp<BinComponent>(ent, out var bin) || bin.Items.Count == 0)
            return;

        var item = bin.Items[^1];
        if (!_bin.TryRemoveFromBin(ent, item, bin))
            return;

        _hands.TryPickupAnyHand(args.User, item);
        args.Handled = true;
    }
}
