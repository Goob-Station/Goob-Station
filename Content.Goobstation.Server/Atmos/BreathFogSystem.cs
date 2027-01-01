using Content.Goobstation.Shared.Atmos;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared.Atmos;
using Robust.Shared.Player;

namespace Content.Goobstation.Server.Atmos;

public sealed partial class BreathFogSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private InternalsSystem _internals = default!;

    private const float MaxTemperature = Atmospherics.T0C + 3f;
    private const float MinPressure = 20f;

    [SubscribeLocalEvent]
    private void OnExhaled(Entity<RespiratorComponent> ent, ref ExhaledGasEvent args)
    {
        if (_internals.AreInternalsWorking(ent.Owner)
            || _atmosphere.GetContainingMixture(ent.Owner) is not { } air
            || air.Temperature > MaxTemperature
            || air.Pressure < MinPressure)
            return;

        RaiseNetworkEvent(new BreathFogEvent(GetNetEntity(ent.Owner)), Filter.Pvs(ent.Owner, entityManager: EntityManager));
    }
}
