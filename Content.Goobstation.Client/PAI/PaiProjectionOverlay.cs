using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Goobstation.Client.PAI;

public sealed class PaiProjectionOverlay(PaiHologramSystem system) : Overlay
{
    private const float ConeOpacity = 0.14f;
    private const float GlintOpacity = 0.3f;
    private const float FadeDistance = 0.75f;
    private const float Padding = 0.1f;

    private static readonly Vector2 GlintSize = new(0.3f, 0.3f);

    private readonly DrawVertexUV2D[] _vertices = new DrawVertexUV2D[6];

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowEntities;

    protected override void Draw(in OverlayDrawArgs args)
    {
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;

        foreach (var (uid, visuals) in system.Projections)
        {
            if (!visuals.Visible || visuals.MapId != args.MapId)
                continue;

            system.UpdateBeam(uid, visuals, eyeRotation);
            DrawProjection(args, visuals, eyeRotation);
        }

        foreach (var visuals in system.Collapsing)
        {
            if (visuals.MapId == args.MapId)
                DrawProjection(args, visuals, eyeRotation);
        }

        args.WorldHandle.UseShader(null);
    }

    private void DrawProjection(in OverlayDrawArgs args, PaiProjectionVisuals visuals, Angle eyeRotation)
    {
        if (!visuals.HasBeam)
            return;

        var from = visuals.From;
        var min = Vector2.Min(from, Vector2.Min(visuals.Upper, visuals.Lower));
        var max = Vector2.Max(from, Vector2.Max(visuals.Upper, visuals.Lower));
        if (!new Box2(min, max).Enlarged(Padding).Intersects(args.WorldAABB))
            return;

        var handle = args.WorldHandle;
        var fade = Math.Clamp(visuals.Clearance / FadeDistance, 0f, 1f);

        DrawCone(handle, visuals, fade);

        visuals.Spot.SetParameter("beamColor", visuals.Color);
        visuals.Spot.SetParameter("opacity", GlintOpacity * fade);
        handle.UseShader(visuals.Spot);
        handle.DrawTextureRect(Texture.White, new Box2Rotated(Box2.CenteredAround(from, GlintSize), -eyeRotation, from));
    }

    private void DrawCone(DrawingHandleWorld handle, PaiProjectionVisuals visuals, float fade)
    {
        var axis = (visuals.Upper + visuals.Lower) / 2f - visuals.From;
        if (axis.LengthSquared() <= 0f)
            return;

        axis = Vector2.Normalize(axis);
        var normal = new Vector2(-axis.Y, axis.X);
        var upper = ToBeamSpace(visuals.Upper - visuals.From, axis, normal);
        var lower = ToBeamSpace(visuals.Lower - visuals.From, axis, normal);

        visuals.Cone.SetParameter("beamColor", visuals.Color);
        visuals.Cone.SetParameter("upper", upper);
        visuals.Cone.SetParameter("lower", lower);
        visuals.Cone.SetParameter("reach", visuals.Reach);
        visuals.Cone.SetParameter("opacity", ConeOpacity * fade);
        visuals.Cone.SetParameter("strain", visuals.Strain);
        visuals.Cone.SetParameter("glitch", visuals.Glitch);

        var length = MathF.Max(upper.X, lower.X) + Padding;
        var top = MathF.Max(upper.Y, 0f) + Padding;
        var bottom = MathF.Min(lower.Y, 0f) - Padding;

        _vertices[0] = ToVertex(new Vector2(0f, bottom), visuals.From, axis, normal);
        _vertices[1] = ToVertex(new Vector2(length, bottom), visuals.From, axis, normal);
        _vertices[2] = ToVertex(new Vector2(length, top), visuals.From, axis, normal);
        _vertices[3] = _vertices[0];
        _vertices[4] = _vertices[2];
        _vertices[5] = ToVertex(new Vector2(0f, top), visuals.From, axis, normal);

        handle.UseShader(visuals.Cone);
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, Texture.White, _vertices);
    }

    private static Vector2 ToBeamSpace(Vector2 offset, Vector2 axis, Vector2 normal)
    {
        return new Vector2(Vector2.Dot(offset, axis), Vector2.Dot(offset, normal));
    }

    private static DrawVertexUV2D ToVertex(Vector2 beam, Vector2 from, Vector2 axis, Vector2 normal)
    {
        return new DrawVertexUV2D(from + axis * beam.X + normal * beam.Y, beam);
    }
}
