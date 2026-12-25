using System.Numerics;
using Content.Client.Clickable;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Utility;
using Robust.Shared.Graphics.RSI;

namespace Content.Goobstation.Client.Visuals;

public sealed partial class SpriteSilhouetteSystem : EntitySystem
{
    [Dependency] private IClickMapManager _clickMap = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private const int ClickMapPadding = 2;

    private readonly Dictionary<(RSI Rsi, RSI.StateId State, RsiDirection Direction, int Frame), Vector2[]> _outlines = new();

    public void GetOutline(Entity<SpriteComponent> ent, Angle eyeRotation, List<Vector2> points)
    {
        points.Clear();

        var sprite = ent.Comp;
        var (position, rotation) = _transform.GetWorldPositionRotation(ent.Owner);
        var screenRotation = (rotation + eyeRotation).Reduced().FlipPositive();
        var cardinal = sprite.SnapCardinals ? screenRotation.GetCardinalDir().ToAngle() : Angle.Zero;
        var entityMatrix = Matrix3Helpers.CreateTransform(position, sprite.NoRotation ? -eyeRotation : rotation - cardinal);
        var spriteMatrix = Matrix3x2.Multiply(sprite.LocalMatrix, entityMatrix);

        foreach (var spriteLayer in sprite.AllLayers)
        {
            if (spriteLayer is not SpriteComponent.Layer layer
                || !_sprite.IsVisible(layer)
                || layer.ActualRsi is not { } rsi
                || !rsi.TryGetState(layer.State, out var state))
                continue;

            var direction = SpriteComponent.Layer.GetDirection(state.RsiDirections, screenRotation);
            layer.GetLayerDrawMatrix(direction, out var layerMatrix);

            if (sprite.EnableDirectionOverride)
                direction = sprite.DirectionOverride.Convert(state.RsiDirections);
            direction = direction.OffsetRsiDir(layer.DirOffset);

            var matrix = Matrix3x2.Multiply(layerMatrix, spriteMatrix);
            foreach (var point in GetFrameOutline(rsi, layer.State, direction, layer.AnimationFrame))
            {
                points.Add(Vector2.Transform(point, matrix));
            }
        }
    }

    private Vector2[] GetFrameOutline(RSI rsi, RSI.StateId state, RsiDirection direction, int frame)
    {
        var key = (rsi, state, direction, frame);
        if (_outlines.TryGetValue(key, out var outline))
            return outline;

        outline = BuildFrameOutline(rsi, state, direction, frame);
        _outlines[key] = outline;
        return outline;
    }

    private Vector2[] BuildFrameOutline(RSI rsi, RSI.StateId state, RsiDirection direction, int frame)
    {
        var size = rsi.Size;
        var width = size.X + ClickMapPadding * 2;
        var height = size.Y + ClickMapPadding * 2;
        var padded = new bool[width * height];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var pixel = new Vector2i(x - ClickMapPadding, y - ClickMapPadding);
                padded[y * width + x] = _clickMap.IsOccluding(rsi, state, direction, frame, pixel);
            }
        }

        var points = new List<Vector2>();
        for (var y = 0; y < size.Y; y++)
        {
            var left = -1;
            var right = -1;
            for (var x = 0; x < size.X; x++)
            {
                if (!IsOpaque(padded, width, x, y))
                    continue;

                if (left < 0)
                    left = x;
                right = x + 1;
            }

            if (left < 0)
                continue;

            points.Add(ToLocal(left, y, size));
            points.Add(ToLocal(right, y, size));
            points.Add(ToLocal(left, y + 1, size));
            points.Add(ToLocal(right, y + 1, size));
        }

        return points.ToArray();
    }

    private static bool IsOpaque(bool[] padded, int width, int pixelX, int pixelY)
    {
        for (var y = 0; y <= ClickMapPadding * 2; y++)
        {
            for (var x = 0; x <= ClickMapPadding * 2; x++)
            {
                if (!padded[(pixelY + y) * width + pixelX + x])
                    return false;
            }
        }

        return true;
    }

    private static Vector2 ToLocal(int x, int y, Vector2i size)
    {
        return new Vector2(x - size.X / 2f, size.Y / 2f - y) / EyeManager.PixelsPerMeter;
    }
}
