// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client.Light;

/// <summary>
/// This exists just to copy <see cref="BeforeLightTargetOverlay"/> to the light render target
/// </summary>
public sealed class AfterLightTargetOverlay : Overlay
{
    public override OverlaySpace Space => OverlaySpace.BeforeLighting;

    [Dependency] private readonly IOverlayManager _overlay = default!;
    [Dependency] private readonly IClyde _clyde = default!; // Goob

    public const int ContentZIndex = LightBlurOverlay.ContentZIndex + 1;

    public AfterLightTargetOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = ContentZIndex;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var viewport = args.Viewport;
        var worldHandle = args.WorldHandle;

        if (viewport.Eye == null)
            return;

        var lightOverlay = _overlay.GetOverlay<BeforeLightTargetOverlay>();
        var lightRes = lightOverlay.GetCachedForViewport(args.Viewport);
        var bounds = args.WorldBounds;

        // Goob start
        if (!lightRes.Drawn)
        {
            worldHandle.RenderInRenderTarget(viewport.LightRenderTarget, () => { }, _clyde.GetClearColor(args.MapUid));
            return;
        }
        // Goob end

        // at 1-1 render scale it's mostly fine but at 4x4 it's way too fkn big
        var lightScale = viewport.LightRenderTarget.Size / (Vector2) viewport.Size;
        var newScale = viewport.RenderScale / (Vector2.One / lightScale);

        var localMatrix =
            viewport.LightRenderTarget.GetWorldToLocalMatrix(viewport.Eye, newScale);
        // Goob start
        var croppedSize = viewport.Size * BeforeLightTargetOverlay.GetScale(viewport);
        var halfDiff = (lightRes.EnlargedLightTarget.Size - croppedSize) / 2f;
        // Goob end

        // Pixels -> Metres -> Half distance.
        // If we're zoomed in need to enlarge the bounds further.
        args.WorldHandle.RenderInRenderTarget(viewport.LightRenderTarget,
            () =>
            {
                // We essentially need to draw the cropped version onto the lightrendertarget.
                var subRegion = UIBox2.FromDimensions(halfDiff, croppedSize); // Goob

                worldHandle.SetTransform(localMatrix);
                worldHandle.DrawTextureRectRegion(lightRes.EnlargedLightTarget.Texture, bounds, subRegion: subRegion);
            }, Color.Transparent);
    }
}