using Content.Goobstation.Shared.Lavaland.Megafauna.Components;
using Content.Goobstation.Shared.Lavaland.Megafauna.Events;
using Content.Goobstation.Shared.Lavaland.MobPhases;
using Content.Shared.Administration.Systems;

namespace Content.Goobstation.Server.Lavaland.Megafauna.Systems;

public sealed partial class MegafaunaRejuvenateSystem : EntitySystem
{
    [Dependency] private RejuvenateSystem _rejuvenate = default!;
    [Dependency] private MobPhasesSystem _phases = default!;

    [SubscribeLocalEvent]
    private void OnMegafaunaShutdown(Entity<MegafaunaRejuvenateComponent> ent, ref MegafaunaShutdownEvent args)
    {
        _rejuvenate.PerformRejuvenate(ent);
        _phases.ResetPhase(ent.Owner);
    }
}
