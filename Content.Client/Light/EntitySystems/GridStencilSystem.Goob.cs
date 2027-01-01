using Robust.Client.Graphics;
using Robust.Shared.Map;

namespace Content.Client.Light.EntitySystems;

public sealed partial class GridStencilSystem
{
    public IRenderTexture GetTileStencil(in OverlayDrawArgs args, string key, Predicate<Tile> predicate)
    {
        return GetTileBoundsStencil(args, key, key, predicate);
    }
}
