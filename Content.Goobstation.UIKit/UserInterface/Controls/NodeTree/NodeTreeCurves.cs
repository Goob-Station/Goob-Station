using System.Numerics;

namespace Content.Goobstation.UIKit.UserInterface.Controls.NodeTree;

/// <summary>
/// The Catmull-Rom splines the tech tree draws its edges with, as pure math so the harness can
/// exercise them outside the engine. Every edge is a chain of spline segments through its layout
/// waypoints (the dummy nodes the layering pass inserts for edges spanning multiple ranks, or the
/// plain two-point path for edges without one): the curve is C1-continuous and passes exactly
/// through every waypoint. Centripetal parameterisation (alpha = 0.5) avoids the cusps and
/// self-intersections uniform Catmull-Rom shows on unevenly spaced points.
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
    /// How far the phantom knots beyond the path's ends are offset from the end waypoints, as a
    /// fraction of a grid cell (the view's Spacing). Duplicating the end waypoints (no offset)
    /// leaves the curve ending tangent to the first/last chord; offsetting the phantom knots
    /// vertically instead pulls the entry/exit tangents toward that direction, giving every edge
    /// its bezier-like S-bend. The curve still passes exactly through both end centres either
    /// way. Measured on the real tech graph (108 nodes / 117 edges, 80x80 node rects): straight
    /// edges cross foreign nodes on 25 of them, 0.35 still leaves 18, 1.2 leaves 2 — one of
    /// which a mid-curve layout corridor conflict no bend ratio fixes — with no loops or cusps
    /// and a ~10px median bulge. Past ~1.5 it only gets worse: long edges start tracking along
    /// the nodes they pass.
    /// </summary>
    public const float EndpointBendRatio = 1.2f;

    /// <summary>
    /// Knot parameterisation exponent: 0.5 is the centripetal choice (chord length raised to it).
    /// </summary>
    private const float Alpha = 0.5f;

    /// <summary>
    /// Point on the Catmull-Rom segment from <paramref name="p1"/> to <paramref name="p2"/> at
    /// local parameter <paramref name="t"/> (0 = start, 1 = end), with <paramref name="p0"/> and
    /// <paramref name="p3"/> the neighbouring waypoints that shape the tangents. The four knots are
    /// spaced by chord length raised to <see cref="Alpha"/> (centripetal parameterisation), and the
    /// segment is evaluated with the Barry–Goldman pyramid basis on that parameterisation.
    /// Zero-length knot intervals (duplicated phantom endpoints, as a zero-bend two-point path
    /// produces) collapse their pyramid point onto the shared waypoint, which keeps the result an
    /// exact straight line.
    /// </summary>
    public static Vector2 EvaluateSegment(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        var t0 = 0f;
        var t1 = t0 + MathF.Pow((p1 - p0).Length(), Alpha);
        var t2 = t1 + MathF.Pow((p2 - p1).Length(), Alpha);
        var t3 = t2 + MathF.Pow((p3 - p2).Length(), Alpha);

        // All four waypoints coincident: nothing to interpolate.
        if (t3 - t0 < 1e-8f)
            return p1;

        var tt = t1 + (t2 - t1) * t;

        // Degenerate knot intervals: the pyramid point on a zero-length interval collapses onto the
        // waypoint both of its endpoints share (the limit of the basis as the interval shrinks).
        var a1 = t1 - t0 < 1e-8f ? p1 : ((t1 - tt) * p0 + (tt - t0) * p1) / (t1 - t0);
        var a3 = t3 - t2 < 1e-8f ? p3 : ((t3 - tt) * p2 + (tt - t2) * p3) / (t3 - t2);

        // The middle segment is the only one that can still be degenerate (p1 == p2 with real
        // neighbours): fall back to a plain linear interpolation so no division is zero.
        if (t2 - t1 < 1e-8f)
            return Vector2.Lerp(p1, p2, t);

        var a2 = ((t2 - tt) * p1 + (tt - t1) * p2) / (t2 - t1);
        var b1 = ((t2 - tt) * a1 + (tt - t0) * a2) / (t2 - t0);
        var b2 = ((t3 - tt) * a2 + (tt - t1) * a3) / (t3 - t1);

        return ((t2 - tt) * b1 + (tt - t1) * b2) / (t2 - t1);
    }

    /// <summary>
    /// Point on the whole spline at normalised parameter <paramref name="t"/> (0 = first waypoint,
    /// 1 = last). The path is sampled segment by segment; the first and last segments reuse their
    /// single real neighbour as the missing phantom point, offset from it by
    /// <paramref name="startBend"/> / <paramref name="endBend"/>. A zero offset (the default)
    /// duplicates the endpoint and keeps the curve ending tangent to the first/last chord;
    /// offsetting the phantom knots vertically instead pulls the entry/exit tangents toward that
    /// direction — the gentle bezier-like bend — while the curve still passes exactly through
    /// both end centres.
    /// </summary>
    /// <param name="path">The waypoints.</param>
    /// <param name="t">Normalised curve parameter, clamped to [0, 1].</param>
    /// <param name="startBend">Offset of the phantom knot before the first waypoint.</param>
    /// <param name="endBend">Offset of the phantom knot after the last waypoint.</param>
    public static Vector2 Evaluate(ReadOnlySpan<Vector2> path, float t, Vector2 startBend = default, Vector2 endBend = default)
    {
        if (path.Length == 0)
            return Vector2.Zero;
        if (path.Length == 1)
            return path[0];

        var span = path.Length - 1;
        var scaled = Math.Clamp(t, 0f, 1f) * span;
        var segment = Math.Min((int)scaled, span - 1);
        var local = scaled - segment;

        var p0 = segment > 0 ? path[segment - 1] : path[0] + startBend;
        var p1 = path[segment];
        var p2 = path[segment + 1];
        var p3 = segment + 2 < path.Length ? path[segment + 2] : path[^1] + endBend;
        return EvaluateSegment(p0, p1, p2, p3, local);
    }

    /// <summary>
    /// How many segments a spline of the given waypoint chain is sampled into: roughly one per
    /// <see cref="PixelsPerSegment"/> pixels of total chord length, clamped to
    /// <see cref="MinSegments"/>..<see cref="MaxSegments"/>.
    /// </summary>
    public static int SegmentCount(ReadOnlySpan<Vector2> path)
    {
        var length = 0f;
        for (var i = 0; i + 1 < path.Length; i++)
            length += (path[i + 1] - path[i]).Length();
        return Math.Clamp((int)MathF.Ceiling(length / PixelsPerSegment), MinSegments, MaxSegments);
    }
}