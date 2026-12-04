using Content.Shared.Weapons.Ranged;
using Robust.Shared.Map;

namespace Content.Shared._Goobstation.Weapons.Ranged;

[ByRefEvent]
public record struct GunShootOverrideEvent(
    EntityUid User,
    List<(EntityUid? Entity, IShootable Shootable)> Ammo,
    EntityCoordinates FromCoordinates,
    EntityCoordinates ToCoordinates,
    bool Handled = false
);
