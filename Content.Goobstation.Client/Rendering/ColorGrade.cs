using System.Numerics;
using Content.Goobstation.Shared.Rendering;

namespace Content.Goobstation.Client.Rendering;

public readonly record struct ColorGrade(Vector3 Tint, Vector3 Shadows, float Saturation, float Contrast)
{
    public static readonly ColorGrade Identity = new(Vector3.One, Vector3.Zero, 1f, 1f);

    private static readonly Vector3 Luma = new(0.2126f, 0.7152f, 0.0722f);

    public bool IsIdentity => Vector3.DistanceSquared(Tint, Vector3.One) < 1e-6f
        && Shadows.LengthSquared() < 1e-6f
        && MathF.Abs(Saturation - 1f) < 1e-3f
        && MathF.Abs(Contrast - 1f) < 1e-3f;

    public static ColorGrade From(AreaTintPrototype proto)
    {
        var tint = Color.FromSrgb(proto.Tint);
        var shadows = Color.FromSrgb(proto.Shadows);
        var rgb = new Vector3(tint.R, tint.G, tint.B);
        var luma = Vector3.Dot(rgb, Luma);
        if (luma > 0.001f)
            rgb /= luma;

        return new ColorGrade(rgb, new Vector3(shadows.R, shadows.G, shadows.B), proto.Saturation, proto.Contrast);
    }

    public static ColorGrade Lerp(ColorGrade a, ColorGrade b, float t)
    {
        return new ColorGrade(Vector3.Lerp(a.Tint, b.Tint, t),
            Vector3.Lerp(a.Shadows, b.Shadows, t),
            MathHelper.Lerp(a.Saturation, b.Saturation, t),
            MathHelper.Lerp(a.Contrast, b.Contrast, t));
    }
}
