using Content.Goobstation.Shared.Economy;
using Robust.Client.GameObjects;

namespace Content.Goobstation.Client.Economy;

public sealed partial class PaymentTerminalSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaymentTerminalComponent, AfterAutoHandleStateEvent>(OnState);
    }

    private void OnState(Entity<PaymentTerminalComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_ui.TryGetOpenUi<PaymentTerminalBoundUserInterface>(ent.Owner, PaymentTerminalUiKey.Key, out var bui))
            bui.Refresh();
    }
}
