using System.Linq;
using Content.Goobstation.Shared.StationRadio.Components;
using Content.Shared.Examine;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Network;

namespace Content.Goobstation.Shared.StationRadio.Systems;

public sealed partial class StationRadioServerSystem : EntitySystem
{
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private INetManager _net = default!;

    [SubscribeLocalEvent]
    private void OnExamine(Entity<StationRadioServerComponent> ent, ref ExaminedEvent args)
    {
        if (!_power.IsPowered(ent.Owner) || !_net.IsServer) // I hate to unpredict this but for whatever reason it shows the wrong number for a second before showing the right one :(
            return;

        ent.Comp.CurrentRadioStats = GetRadioStats();
        Dirty(ent);

        var stats = ent.Comp.CurrentRadioStats;

        args.PushMarkup(Loc.GetString("radio-listeners", ("TotalRadios", stats.TotalRadios), ("Listeners", stats.Listeners)));
    }

    private RadioStats GetRadioStats()
    {
        var query = EntityQuery<StationRadioReceiverComponent>().ToArray();

        var total = query.Count();
        var listeners = query.Count(radio => radio.Active);

        return new RadioStats(total, listeners);
    }
}

[Serializable]
public record RadioStats(float TotalRadios, float Listeners);

