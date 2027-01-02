namespace Content.Server.Atmos.EntitySystems;

public sealed partial class GasTileOverlaySystem
{
    private const float FullAirMoles = 75f;
    private const float NoAirMoles = 5f;
    private const float ThinnessTolerance = 0.75f;

    private static byte GetAirThinness(TileAtmosphere tile, byte previous)
    {
        if (tile.Space || tile.Hotspot.Valid || tile.Air == null)
            return 0;

        var thinness = (FullAirMoles - tile.Air.TotalMoles) / (FullAirMoles - NoAirMoles) * MaxAirThinness;
        if (thinness <= 0f)
            return 0;

        if (thinness >= MaxAirThinness)
            return MaxAirThinness;

        return MathF.Abs(thinness - previous) < ThinnessTolerance ? previous : (byte) MathF.Round(thinness);
    }
}
