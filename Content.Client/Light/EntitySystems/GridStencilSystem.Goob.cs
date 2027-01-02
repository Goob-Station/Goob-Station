using Content.Shared.Maps;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client.Light.EntitySystems;

public sealed partial class GridStencilSystem
{
    private static readonly ProtoId<ShaderPrototype> MaskShader = "TileMask";
    private static readonly Color EmptyMask = new(0f, 0f, 0f, 0f);

    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ITileDefinitionManager _tileDefs = default!;

    private ShaderInstance _maskShader = default!;
    private Func<Tile, Color?> _getMaskColor = default!;

    public override void Initialize()
    {
        base.Initialize();

        _maskShader = _proto.Index(MaskShader).Instance();
        _getMaskColor = GetMaskColor;
    }

    private Color? GetMaskColor(Tile tile)
    {
        var station = !tile.IsEmpty && _tileDefs[tile.TypeId] is not ContentTileDefinition { ShowsSpace: true };
        var covered = !_turf.IsSpace(tile);
        if (!station && !covered)
            return null;

        return new Color(station ? 1f : 0f, covered ? 1f : 0f, station && covered ? 1f : 0f);
    }
}
