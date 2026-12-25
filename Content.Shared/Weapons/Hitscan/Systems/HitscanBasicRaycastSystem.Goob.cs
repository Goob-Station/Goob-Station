using System.Linq;
using Content.Shared._DV.Carrying;
using Robust.Shared.Physics;

namespace Content.Shared.Weapons.Hitscan.Systems;

public sealed partial class HitscanBasicRaycastSystem
{
    private IEnumerable<RayCastResults> ExcludePiggybackMount(EntityUid shooter, IEnumerable<RayCastResults> results)
    {
        if (!TryComp<BeingCarriedComponent>(shooter, out var carried) || !carried.Piggyback)
            return results;

        var mount = carried.Carrier;
        return results.Where(r => r.HitEntity != mount);
    }
}
