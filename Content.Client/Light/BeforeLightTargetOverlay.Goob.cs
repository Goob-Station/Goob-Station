using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Graphics;

namespace Content.Client.Light;

public sealed partial class BeforeLightTargetOverlay
{
    private const float PixelsPerTile = 24f;

    public static readonly TextureSampleParameters SmoothSampling = new() { Filter = true };

    public static Vector2 GetScale(IClydeViewport viewport)
    {
        var lightScale = viewport.LightRenderTarget.Size / (Vector2) viewport.Size;
        return Vector2.Min(lightScale, new Vector2(PixelsPerTile / EyeManager.PixelsPerMeter) / viewport.RenderScale);
    }

    internal Color? BeginDraw(CachedResources res, EntityUid mapUid)
    {
        if (res.Drawn)
            return null;

        res.Drawn = true;
        return _clyde.GetClearColor(mapUid);
    }

    private static Vector2i GetTargetSize(IClydeViewport viewport, int skirting)
    {
        var scale = GetScale(viewport);
        var lightScale = viewport.LightRenderTarget.Size / (Vector2) viewport.Size;
        var size = viewport.Size * scale + new Vector2(skirting) * scale / lightScale;
        return new Vector2i((int) MathF.Ceiling(size.X), (int) MathF.Ceiling(size.Y));
    }
}
