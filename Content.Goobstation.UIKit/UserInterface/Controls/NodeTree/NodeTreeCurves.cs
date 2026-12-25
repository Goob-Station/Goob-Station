using System.Numerics;

namespace Content.Goobstation.UIKit.UserInterface.Controls.NodeTree;

/// <summary>
/// The cubic Bezier curves the tech tree draws its edges with, as pure math so the harness can
/// exercise them outside the engine. Every edge is one curve between the two node centres: both
/// control points sit on the rank axis through their endpoint, so a curve leaves and enters its
/// nodes tangent to the rank axis — straight out of the icon — and never shears across a rank.
/// Same-rank edges (zero vertical delta) collapse to the straight line between the centres.
/// </summary>
public static class NodeTreeCurves
{
    /// <summary>
    /// Target length of one sampled segment, in pixels. The stroke is a sampled ribbon, so the
    /// curve gets more samples the longer it is — short edges stay cheap, long ones stay smooth.
    /// </summary>
    public const float PixelsPerSegment = 10f;

    /// <summary>
    /// Segment-count floor and ceiling: short curves still get enough samples to look smooth, and
    /// long ones never allocate beyond this (the view sizes its vertex buffers for the ceiling).
    /// </summary>
    public const int MinSegments = 12;
    public const int MaxSegments = 96;

    /// <summary>
    /// The two control points for the curve from <paramref name="from"/> to <paramref name="to"/>:
    /// each handle sits on the vertical through its own endpoint, a fraction <paramref name="k"/>
    /// of the vertical delta away, so the curve starts and ends tangent to the rank axis.
    /// </summary>
    public static (Vector2 C1, Vector2 C2) ControlPoints(Vector2 from, Vector2 to, float k = 0.5f)
    {
        var dy = (to.Y - from.Y) * k;
        return (from + new Vector2(0f, dy), to - new Vector2(0f, dy));
    }

    /// <summary>Point on the cubic Bezier at parameter <paramref name="t"/> (0 = start, 1 = end).</summary>
    public static Vector2 Evaluate(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        var u = 1f - t;
        var uu = u * u;
        var tt = t * t;
        return uu * u * p0 + 3f * uu * t * p1 + 3f * u * tt * p2 + tt * t * p3;
    }

    /// <summary>
    /// How many segments a curve of the given chord length is sampled into: roughly one per
    /// <see cref="PixelsPerSegment"/> pixels, clamped to <see cref="MinSegments"/>..<see cref="MaxSegments"/>.
    /// </summary>
    public static int SegmentCount(float chordLength)
    {
        return Math.Clamp((int)MathF.Ceiling(chordLength / PixelsPerSegment), MinSegments, MaxSegments);
    }
}