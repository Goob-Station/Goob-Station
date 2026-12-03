using Content.Goobstation.Shared.Lavaland.Megafauna.Components;
using Content.Goobstation.Shared.Lavaland.Megafauna.Events;
using Content.Shared.Administration.Systems;

namespace Content.Goobstation.Server.Lavaland.Megafauna.Systems;

public sealed partial class MegafaunaRejuvenateSystem : EntitySystem
{
    [Dependency] private RejuvenateSystem _rejuvenate = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MegafaunaRejuvenateComponent, MegafaunaShutdownEvent>(OnMegafaunaShutdown);
    }

    private void OnMegafaunaShutdown(Entity<MegafaunaRejuvenateComponent> ent, ref MegafaunaShutdownEvent args)
        => _rejuvenate.PerformRejuvenate(ent);
}
