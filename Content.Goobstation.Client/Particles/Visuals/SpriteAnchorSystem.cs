using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Utility;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;

namespace Content.Goobstation.Client.Particles.Visuals;

public sealed partial class SpriteAnchorSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const float SpriteSize = 32f;

    public static Vector2 PixelToOffset(Vector2 pixel)
    {
        return new Vector2(pixel.X + 0.5f - SpriteSize / 2f, SpriteSize / 2f - pixel.Y - 0.5f) / EyeManager.PixelsPerMeter;
    }

    public Direction GetFacing(Entity<SpriteComponent> ent)
    {
        if (ent.Comp.EnableDirectionOverride)
            return ent.Comp.DirectionOverride;

        var angle = (_transform.GetWorldRotation(ent.Owner) + _eye.CurrentEye.Rotation).Reduced().FlipPositive();
        return SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, angle).Convert();
    }

    public MapCoordinates GetPosition(Entity<SpriteComponent> ent, Vector2 offset, Direction facing = Direction.South)
    {
        var (position, worldRotation) = _transform.GetWorldPositionRotation(ent.Owner);
        var eyeRotation = _eye.CurrentEye.Rotation;
        var rotation = worldRotation - facing.ToAngle();
        if (ent.Comp.NoRotation)
            rotation = -eyeRotation;
        else if (ent.Comp.SnapCardinals)
            rotation = worldRotation - (worldRotation + eyeRotation).Reduced().FlipPositive().RoundToCardinalAngle();

        var matrix = Matrix3x2.Multiply(ent.Comp.LocalMatrix, Matrix3Helpers.CreateTransform(position, rotation));
        return new MapCoordinates(Vector2.Transform(offset, matrix), Transform(ent).MapID);
    }
}
