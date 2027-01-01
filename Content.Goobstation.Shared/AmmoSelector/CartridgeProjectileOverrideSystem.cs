using Content.Goobstation.Common.AmmoSelector;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;

namespace Content.Goobstation.Shared.AmmoSelector;

public sealed partial class CartridgeProjectileOverrideSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnTakeAmmo(Entity<CartridgeProjectileOverrideComponent> ent, ref TakeAmmoEvent args)
    {
        if (ent.Comp.Proto is null)
            return;

        foreach (var (_, shootable) in args.Ammo)
        {
            if (shootable is CartridgeAmmoComponent cartridge)
            {
                cartridge.Prototype = ent.Comp.Proto.Value;
            }
        }
    }
}
