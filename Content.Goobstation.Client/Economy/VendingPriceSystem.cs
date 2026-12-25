using Content.Client._Funkystation.VendingMachines;
using Content.Goobstation.Shared.Economy;
using Content.Shared.VendingMachines;
using Robust.Client.GameObjects;

namespace Content.Goobstation.Client.Economy;

public sealed partial class VendingPriceSystem : SharedVendingPriceSystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VendingPriceComponent, AfterAutoHandleStateEvent>(OnPriceState);
        SubscribeLocalEvent<CashCreditComponent, AfterAutoHandleStateEvent>(OnCreditState);
    }

    private void OnPriceState(Entity<VendingPriceComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent);
    }

    private void OnCreditState(Entity<CashCreditComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent);
    }

    private void Refresh(EntityUid uid)
    {
        if (_ui.TryGetOpenUi<BoundUserInterface>(uid, VendingMachineUiKey.Key, out var bui) && bui is IVendingMachineBoundUi vending)
            vending.UpdateAmounts();
    }

    protected override bool TryCharge(Entity<VendingPriceComponent> ent, EntityUid user, string item, int price)
    {
        return false;
    }
}
