using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Multicharger.Components;

/// <summary>
/// This entity is currently inside the charging slot of an entity with <see cref="MultiChargerComponent"/>.
/// Added regardless whether or not the charger is powered.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class InsideMultiChargerComponent : Component;
