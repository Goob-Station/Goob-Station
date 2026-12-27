using System.Numerics;
using Content.Goobstation.Shared.ContinuousBeam;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.ContinuousBeam;

public sealed partial class ContinuousBeamOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded";

    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IPlayerManager _player = default!;

    private readonly ContinuousBeamSystem _beam;
    private readonly SpriteSystem _sprite;
    private readonly SharedTransformSystem _transform;
    private readonly ShaderInstance _shader;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public ContinuousBeamOverlay()
    {
        IoCManager.InjectDependencies(this);
        _beam = _entMan.System<ContinuousBeamSystem>();
        _sprite = _entMan.System<SpriteSystem>();
        _transform = _entMan.System<SharedTransformSystem>();
        _shader = _proto.Index(UnshadedShader).Instance();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var curTime = _timing.RealTime;
        var drewAny = false;
        var localEntity = _player.LocalEntity;
        var mouse = _eye.PixelToMap(_input.MouseScreenPosition);

        var query = _entMan.EntityQueryEnumerator<ContinuousBeamComponent>();
        while (query.MoveNext(out var uid, out var beam))
        {
            if (!beam.Active)
                continue;

            Vector2? aim = null;
            if (beam.AimDirection != null
                && localEntity != null
                && beam.Shooter == localEntity
                && mouse.MapId == args.MapId)
            {
                var toMouse = mouse.Position - _transform.GetWorldPosition(uid);
                if (toMouse.LengthSquared() > 0.0001f)
                    aim = toMouse;
            }

            if (!_beam.TryTrace((uid, beam), null, out var trace, aim) || trace.Start.MapId != args.MapId)
                continue;

            if (trace.Length <= 0f)
                continue;

            var end = trace.Start.Position + trace.Direction * trace.Length;
            var bounds = new Box2(Vector2.Min(trace.Start.Position, end), Vector2.Max(trace.Start.Position, end)).Enlarged(beam.Width);
            if (!bounds.Intersects(args.WorldAABB))
                continue;

            if (!drewAny)
            {
                handle.UseShader(_shader);
                drewAny = true;
            }

            var texture = _sprite.GetFrame(beam.Sprite, curTime);
            handle.SetTransform(Matrix3Helpers.CreateTransform(trace.Start.Position, trace.Direction.ToAngle()));

            var halfWidth = beam.Width / 2f;
            var fullSegments = (int) MathF.Floor(trace.Length);
            for (var i = 0; i < fullSegments; i++)
            {
                handle.DrawTextureRect(texture, new Box2(i, -halfWidth, i + 1, halfWidth));
            }

            var remainder = trace.Length - fullSegments;
            if (remainder > 0.01f)
            {
                var region = new UIBox2(0, 0, texture.Width * remainder, texture.Height);
                handle.DrawTextureRectRegion(texture, new Box2(fullSegments, -halfWidth, fullSegments + remainder, halfWidth), null, region);
            }
        }

        if (!drewAny)
            return;

        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(null);
    }
}
