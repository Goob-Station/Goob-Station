using Content.Goobstation.Shared.Economy;
using Content.Server.Cargo.Systems;
using Content.Shared.VendingMachines;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.Economy;

public sealed partial class VendingPriceSystem : SharedVendingPriceSystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private EconomyPaymentSystem _payment = default!;
    [Dependency] private PricingSystem _pricing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VendingPriceComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<VendingPriceComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<VendingMachineComponent>(ent, out var vending)
            || !_proto.TryIndex(vending.PackPrototypeId, out var pack))
            return;

        ent.Comp.Prices.Clear();
        foreach (var id in pack.StartingInventory.Keys)
        {
            if (!_proto.TryIndex(id, out var proto))
                continue;

            var price = (int) Math.Round(_pricing.GetEstimatedPrice(proto) * ent.Comp.Multiplier);
            ent.Comp.Prices[id] = Math.Max(ent.Comp.MinimumPrice, price);
        }

        Dirty(ent);
    }

    protected override bool TryCharge(Entity<VendingPriceComponent> ent, EntityUid user, string item, int price)
    {
        var name = _proto.TryIndex(item, out var proto) ? proto.Name : item;
        if (!_payment.TryPay(ent, user, price, Loc.GetString("bank-transaction-vending", ("item", name))))
            return false;

        _payment.DepositToTreasury(ent, price);
        return true;
    }
}
