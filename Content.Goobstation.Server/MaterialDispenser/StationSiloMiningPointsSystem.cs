using Content.Goobstation.Common.Materials;
using Content.Shared._DV.Salvage.Components;
using Content.Shared.UserInterface;

namespace Content.Goobstation.Server.MaterialDispenser;

public sealed partial class StationSiloMiningPointsSystem : EntitySystem
{
    [Dependency] private GlobalSiloSystem _silo = default!;

    [SubscribeLocalEvent]
    private void OnRefresh(Entity<MiningPointsLatheComponent> ent, ref RefreshStationSiloEvent args)
    {
        Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnUiOpen(Entity<MiningPointsLatheComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        Refresh(ent);
    }

    private void Refresh(Entity<MiningPointsLatheComponent> ent)
    {
        var linked = _silo.FindSilo(ent) is { } silo && Transform(silo.Owner).MapID == Transform(ent).MapID;
        if (ent.Comp.StationSilo == linked)
            return;

        ent.Comp.StationSilo = linked;
        Dirty(ent);
    }
}
