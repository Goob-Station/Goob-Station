using System.Numerics;
using Content.Goobstation.Shared.Medical.PatientCare;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Utility;
using Robust.Shared.Enums;
using Robust.Shared.Graphics.RSI;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Goobstation.Client.Medical;

public sealed class PatientLineOverlay : Overlay
{
    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    private const float MinDroop = 3f;
    private const float ExtraDroop = 9f;
    private const float ShadeFactor = 0.55f;
    private const float ViewMargin = 3f;

    private static readonly Color Tape = Color.FromHex("#ECEEF0");
    private static readonly Color TapeShade = Color.FromHex("#A8B0B8");

    private readonly IEntityManager _entMan;
    private readonly AppearanceSystem _appearance;
    private readonly TransformSystem _transform;

    private readonly List<Vector2i> _points = new();

    public PatientLineOverlay(IEntityManager entMan)
    {
        ZIndex = (int) DrawDepth.OverMobs;

        _entMan = entMan;
        _appearance = entMan.System<AppearanceSystem>();
        _transform = entMan.System<TransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.Viewport.Eye is not { } eye)
            return;

        var handle = args.WorldHandle;
        var bounds = args.WorldAABB.Enlarged(ViewMargin);
        var xformQuery = _entMan.GetEntityQuery<TransformComponent>();
        var spriteQuery = _entMan.GetEntityQuery<SpriteComponent>();

        handle.UseShader(null);
        var query = _entMan.EntityQueryEnumerator<PatientLineComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var line, out var sprite, out var xform))
        {
            if (line.Patient is not { } patient
                || !sprite.Visible
                || xform.MapID != args.MapId
                || !xformQuery.TryComp(patient, out var patientXform)
                || !spriteQuery.TryComp(patient, out var patientSprite)
                || !patientSprite.Visible
                || patientXform.MapID != args.MapId)
                continue;

            var start = GetMachinePoint(sprite, xform, line.LineOffset, eye.Rotation);
            if (!bounds.Contains(start))
                continue;

            var end = GetPatientPoint(patientSprite, patientXform, line.Attachment, eye.Rotation);
            var color = _appearance.TryGetData<Color>(uid, PatientLineVisuals.Fluid, out var fluid) && fluid.A > 0f
                ? fluid.WithAlpha(1f)
                : line.LineColor;

            BuildCurve(eye.Rotation.RotateVec(end - start) * EyeManager.PixelsPerMeter, line.Range * EyeManager.PixelsPerMeter);
            handle.SetTransform(Matrix3Helpers.CreateTransform(start, -eye.Rotation));
            DrawLine(handle, color, line.Attachment != PatientLineAttachment.Face);
        }

        handle.SetTransform(Matrix3x2.Identity);
    }

    private Vector2 GetMachinePoint(SpriteComponent sprite, TransformComponent xform, Vector2 offset, Angle eyeRotation)
    {
        var (position, rotation) = _transform.GetWorldPositionRotation(xform);
        if (sprite.NoRotation)
            rotation = -eyeRotation;
        else if (sprite.SnapCardinals)
            rotation -= (rotation + eyeRotation).Reduced().FlipPositive().RoundToCardinalAngle();

        return ToWorld(sprite, position, rotation, offset);
    }

    private Vector2 GetPatientPoint(
        SpriteComponent sprite,
        TransformComponent xform,
        PatientLineAttachment attachment,
        Angle eyeRotation)
    {
        var (position, rotation) = _transform.GetWorldPositionRotation(xform);
        var angle = (rotation + eyeRotation).Reduced().FlipPositive();
        var direction = SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, angle);
        var facing = sprite.EnableDirectionOverride
            ? sprite.DirectionOverride.Convert(RsiDirectionType.Dir4)
            : direction;

        var offset = GetBodyOffset(attachment, facing);
        if (sprite.NoRotation)
            return ToWorld(sprite, position, -eyeRotation, offset);

        offset = (-direction.Convert().ToAngle()).RotateVec(offset);
        return ToWorld(sprite, position, rotation, offset);
    }

    private static Vector2 ToWorld(SpriteComponent sprite, Vector2 position, Angle rotation, Vector2 offset)
    {
        return position + rotation.RotateVec(Vector2.Transform(offset, sprite.LocalMatrix));
    }

    private static Vector2 GetBodyOffset(PatientLineAttachment attachment, RsiDirection facing)
    {
        var pixels = (attachment, facing) switch
        {
            (PatientLineAttachment.LeftArm, RsiDirection.South) => new Vector2(6.5f, -0.5f),
            (PatientLineAttachment.LeftArm, RsiDirection.North) => new Vector2(-5.5f, -0.5f),
            (PatientLineAttachment.LeftArm, RsiDirection.East) => new Vector2(3.5f, -0.5f),
            (PatientLineAttachment.LeftArm, _) => new Vector2(2.5f, -0.5f),
            (PatientLineAttachment.RightArm, RsiDirection.South) => new Vector2(-5.5f, -0.5f),
            (PatientLineAttachment.RightArm, RsiDirection.North) => new Vector2(6.5f, -0.5f),
            (PatientLineAttachment.RightArm, RsiDirection.East) => new Vector2(-1.5f, -0.5f),
            (PatientLineAttachment.RightArm, _) => new Vector2(-2.5f, -0.5f),
            (PatientLineAttachment.Face, RsiDirection.South) => new Vector2(-0.5f, 5.5f),
            (PatientLineAttachment.Face, RsiDirection.North) => new Vector2(4.5f, 6.5f),
            (PatientLineAttachment.Face, RsiDirection.East) => new Vector2(4.5f, 5.5f),
            (PatientLineAttachment.Face, _) => new Vector2(-4.5f, 5.5f),
            _ => new Vector2(0.5f, 0.5f),
        };

        return pixels / EyeManager.PixelsPerMeter;
    }

    private void BuildCurve(Vector2 end, float range)
    {
        var slack = Math.Clamp(1f - end.Length() / range, 0f, 1f);
        var low = MathF.Min(0f, end.Y) - MinDroop - ExtraDroop * slack;
        var first = new Vector2(end.X * 0.2f, low);
        var second = new Vector2(end.X * 0.8f, low);
        var steps = (int) (first.Length() + (second - first).Length() + (end - second).Length()) + 1;

        _points.Clear();
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (float) steps;
            var u = 1f - t;
            var point = first * (3f * u * u * t) + second * (3f * u * t * t) + end * (t * t * t);
            var pixel = new Vector2i((int) MathF.Round(point.X), (int) MathF.Round(point.Y));
            if (_points.Count == 0 || _points[^1] != pixel)
                _points.Add(pixel);
        }
    }

    private void DrawLine(DrawingHandleWorld handle, Color color, bool taped)
    {
        var shade = new Color(color.R * ShadeFactor, color.G * ShadeFactor, color.B * ShadeFactor);
        foreach (var point in _points)
        {
            DrawPixels(handle, point.X + 1, point.Y, 1, 1, shade);
            DrawPixels(handle, point.X, point.Y - 1, 1, 1, shade);
        }

        foreach (var point in _points)
        {
            DrawPixels(handle, point.X, point.Y, 1, 1, color);
        }

        if (!taped)
            return;

        var end = _points[^1];
        DrawPixels(handle, end.X - 1, end.Y, 3, 2, Tape);
        DrawPixels(handle, end.X - 1, end.Y - 1, 3, 1, TapeShade);
    }

    private static void DrawPixels(DrawingHandleWorld handle, int x, int y, int width, int height, Color color)
    {
        const float scale = 1f / EyeManager.PixelsPerMeter;
        var left = (x - 0.5f) * scale;
        var bottom = (y - 0.5f) * scale;
        handle.DrawRect(new Box2(left, bottom, left + width * scale, bottom + height * scale), color);
    }
}
