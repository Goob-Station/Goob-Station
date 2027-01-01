namespace Content.Goobstation.Common.Atmos;

[ByRefEvent]
public readonly record struct AirRushEvent(Vector2i Tile, float PressureDifference);
