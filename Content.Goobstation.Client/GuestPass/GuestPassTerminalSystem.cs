using Content.Goobstation.Shared.GuestPass;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;

namespace Content.Goobstation.Client.GuestPass;

public sealed partial class GuestPassTerminalSystem : SharedGuestPassTerminalSystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;

    [SubscribeLocalEvent]
    private void OnState(Entity<GuestPassTerminalComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnInserted(Entity<GuestPassTerminalComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<GuestPassTerminalComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        Refresh(ent);
    }

    private void Refresh(Entity<GuestPassTerminalComponent> ent)
    {
        if (_ui.TryGetOpenUi<GuestPassTerminalBoundUserInterface>(ent.Owner, GuestPassTerminalUiKey.Key, out var bui))
            bui.Refresh();
    }
}
