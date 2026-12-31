using System.Numerics;
using Content.Goobstation.Shared.Emoting.Interactions.Leaning;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Goobstation.Client.Emoting.Leaning;

public sealed partial class WallLeanVisualsSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<WallLeaningComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        _sprite.SetOffset((ent, sprite), sprite.Offset - ent.Comp.AppliedOffset);
        _sprite.SetRotation((ent, sprite), sprite.Rotation - ent.Comp.AppliedRotation);
        ent.Comp.AppliedOffset = Vector2.Zero;
        ent.Comp.AppliedRotation = Angle.Zero;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var eyeRotation = _eye.CurrentEye.Rotation;
        var query = EntityQueryEnumerator<WallLeaningComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var leaning, out var sprite, out var xform))
        {
            var target = Vector2.Zero;
            var rotation = Angle.Zero;
            if (Exists(leaning.Wall))
            {
                var delta = _transform.GetWorldPosition(leaning.Wall) - _transform.GetWorldPosition(xform);
                if (delta.LengthSquared() > 0.0001f)
                {
                    var cardinal = MathF.Abs(delta.X) >= MathF.Abs(delta.Y)
                        ? new Vector2(MathF.Sign(delta.X), 0f)
                        : new Vector2(0f, MathF.Sign(delta.Y));
                    var worldOffset = cardinal * leaning.Distance;
                    target = sprite.NoRotation
                        ? eyeRotation.RotateVec(worldOffset)
                        : (-_transform.GetWorldRotation(xform)).RotateVec(worldOffset);

                    if (sprite.NoRotation && MathF.Abs(target.X) > MathF.Abs(target.Y))
                    {
                        rotation = leaning.Tilt * -MathF.Sign(target.X);
                        var feet = new Vector2(0f, -leaning.TiltPivotHeight);
                        target += feet - rotation.RotateVec(feet);
                    }
                }
            }

            if (target == leaning.AppliedOffset && rotation == leaning.AppliedRotation)
                continue;

            _sprite.SetOffset((uid, sprite), sprite.Offset - leaning.AppliedOffset + target);
            _sprite.SetRotation((uid, sprite), sprite.Rotation - leaning.AppliedRotation + rotation);
            leaning.AppliedOffset = target;
            leaning.AppliedRotation = rotation;
        }
    }
}
