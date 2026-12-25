using Content.Goobstation.Common.Economy;
using Robust.Shared.Network;

namespace Content.Goobstation.Shared.Economy;

public abstract partial class SharedVendingPriceSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VendingPriceComponent, VendingPurchaseAttemptEvent>(OnPurchaseAttempt);
    }

    private void OnPurchaseAttempt(Entity<VendingPriceComponent> ent, ref VendingPurchaseAttemptEvent args)
    {
        if (!args.Regular || !ent.Comp.Prices.TryGetValue(args.Item, out var price) || price <= 0)
            return;

        if (_net.IsClient)
        {
            args.Cancelled = true;
            args.Silent = true;
            return;
        }

        if (!TryCharge(ent, args.User, args.Item, price))
            args.Cancelled = true;
    }

    protected abstract bool TryCharge(Entity<VendingPriceComponent> ent, EntityUid user, string item, int price);
}
