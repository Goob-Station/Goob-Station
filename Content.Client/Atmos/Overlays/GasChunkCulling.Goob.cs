using Content.Shared.Atmos;
using Content.Shared.Atmos.EntitySystems;

namespace Content.Client.Atmos.Overlays;

internal static class GasChunkCulling
{
    public static bool IsVisible(this GasOverlayChunk chunk, Box2i bounds)
    {
        var origin = chunk.Origin;
        return origin.X <= bounds.Right
            && origin.Y <= bounds.Top
            && origin.X + SharedGasTileOverlaySystem.ChunkSize > bounds.Left
            && origin.Y + SharedGasTileOverlaySystem.ChunkSize > bounds.Bottom;
    }
}
