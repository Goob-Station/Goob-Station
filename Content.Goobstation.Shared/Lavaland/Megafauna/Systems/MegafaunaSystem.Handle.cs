using Content.Goobstation.Shared.Lavaland.Aggression;
using Content.Goobstation.Shared.Lavaland.Megafauna.Components;
using Content.Goobstation.Shared.Lavaland.Megafauna.Events;
using Content.Shared.Mobs;

namespace Content.Goobstation.Shared.Lavaland.Megafauna.Systems;

public sealed partial class MegafaunaSystem
{
    [SubscribeLocalEvent]
    private void OnMegafaunaStartup(Entity<MegafaunaAiComponent> ent, ref MegafaunaStartupEvent args)
    {
        var nextAction = _timing.CurTime + TimeSpan.FromSeconds(ent.Comp.StartingDelay);
        ent.Comp.Schedule[nextAction] = ent.Comp.Selector;
    }

    [SubscribeLocalEvent]
    private void OnMegafaunaShutdown(Entity<MegafaunaAiComponent> ent, ref MegafaunaShutdownEvent args)
    {
        ent.Comp.Schedule.Clear();
    }

    [SubscribeLocalEvent]
    private void OnAggressorAdded(Entity<MegafaunaAiComponent> ent, ref AggressorAddedEvent args)
    {
        if (ent.Comp.Active) return;

        StartupMegafauna(ent);
    }

    [SubscribeLocalEvent]
    private void OnAggressorRemoved(Entity<MegafaunaAiComponent> ent, ref AggressorRemovedEvent args)
    {
        if (!ent.Comp.Active || !TryComp<AggressiveComponent>(ent, out var aggressive) || aggressive.Aggressors.Count != 0) return;

        ShutdownMegafauna(ent);
    }

    [SubscribeLocalEvent]
    private void OnStateChanged(Entity<MegafaunaAiComponent> ent, ref MobStateChangedEvent args)
    {
        if (!ent.Comp.Active || !_mobState.IsDead(ent)) return;

        KillMegafauna(ent);
    }
}
