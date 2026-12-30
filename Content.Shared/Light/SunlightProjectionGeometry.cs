// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;

namespace Content.Shared.Light;

public readonly record struct SunlightGlassStrip(float NearDepth, SunlightGlassBeam Beam);

public static class SunlightProjectionGeometry
{
    // The fixtures use convex polygons of at most eight points. Extrusion adds two vertices,
    // and clipping against a rectangle can add four more.
    public const int MaxVertices = 16;

    /// <summary>Extrudes the light-facing contour of a CCW convex polygon in world space.</summary>
    public static int Project(ReadOnlySpan<Vector2> contour, Matrix3x2 localToWorld, Vector2 direction,
        float farDepth, Span<Vector2> result)
    {
        var across = new Vector2(-direction.Y, direction.X);
        var min = 0;
        var max = 0;
        var minOffset = float.PositiveInfinity;
        var maxOffset = float.NegativeInfinity;
        var minOffsetDepth = float.PositiveInfinity;
        var maxOffsetDepth = float.PositiveInfinity;
        var closestDepth = float.PositiveInfinity;
        var backDepth = float.NegativeInfinity;

        for (var i = 0; i < contour.Length; i++)
        {
            var point = Vector2.Transform(contour[i], localToWorld);
            var offset = Vector2.Dot(point, across);
            var depth = Vector2.Dot(point, direction);
            if (offset < minOffset || offset == minOffset && depth < minOffsetDepth)
                (min, minOffset, minOffsetDepth) = (i, offset, depth);
            if (offset > maxOffset || offset == maxOffset && depth < maxOffsetDepth)
                (max, maxOffset, maxOffsetDepth) = (i, offset, depth);
            closestDepth = Math.Min(closestDepth, depth);
            backDepth = Math.Max(backDepth, depth);
        }

        if (maxOffset <= minOffset || closestDepth >= farDepth)
            return 0;

        // A contour can extend beyond the receiver. Keeping the extrusion convex makes
        // the result safe to clip and draw as one fan, even at rotation extremes.
        farDepth = Math.Max(farDepth, backDepth);
        var count = 0;
        for (var i = max;; i = (i + 1) % contour.Length)
        {
            result[count++] = Vector2.Transform(contour[i], localToWorld);
            if (i == min)
                break;
        }

        result[count] = result[count - 1] + direction * (farDepth - minOffsetDepth);
        result[count + 1] = result[0] + direction * (farDepth - maxOffsetDepth);
        return count + 2;
    }

    // Keep the CPU bounds covering the transmission shader's maximum filter radius.
    private const float GlassPadding = 0.7f;
    private const float MinBand = 0.00001f;
    public const int MaxGlassStrips = MaxVertices;

    /// <summary>
    /// Splits the glass into bands with linear entrance and exit depths. The optical length of a ray
    /// is the difference between those depths, even when it only crosses the corner of a pane.
    /// </summary>
    public static int GetGlassStrips(ReadOnlySpan<Vector2> contour, Matrix3x2 localToWorld, Vector2 direction,
        float farDepth, Span<SunlightGlassStrip> result, Span<Vector2> lightContour)
    {
        if (contour.Length < 3)
            return 0;

        lightContour = lightContour[..contour.Length];
        var across = new Vector2(-direction.Y, direction.X);
        var low = float.PositiveInfinity;
        var end = float.NegativeInfinity;
        for (var i = 0; i < contour.Length; i++)
        {
            var point = Vector2.Transform(contour[i], localToWorld);
            var offset = Vector2.Dot(point, across);
            lightContour[i] = new Vector2(offset, Vector2.Dot(point, direction));
            low = Math.Min(low, offset);
            end = Math.Max(end, offset);
        }

        var thickness = FindThickness(lightContour);
        if (thickness <= MinBand || end - low <= MinBand)
            return 0;

        var count = 0;
        while (end - low > MinBand)
        {
            var high = end;
            foreach (var point in lightContour)
            {
                if (point.X > low + MinBand)
                    high = Math.Min(high, point.X);
            }

            var (entry, exit) = GetBandDepths(lightContour, low, high);
            var depth = Math.Min(exit.X, exit.Y);
            if (depth < farDepth)
            {
                var chord = Vector2.Max(exit - entry, Vector2.Zero) / thickness;
                var slope = (exit.Y - exit.X) / (high - low);
                var beam = new SunlightGlassBeam(exit.X, low, slope, high, chord.X, chord.Y);
                result[count++] = new SunlightGlassStrip(depth, beam);
            }

            low = high;
        }

        return count;
    }

    private static (Vector2 Entry, Vector2 Exit) GetBandDepths(ReadOnlySpan<Vector2> contour, float low, float high)
    {
        // Select the supporting edges inside the band, then extend them to its ends. Sampling
        // the outermost vertex directly can turn one end of a nearly axis-aligned pane into a
        // zero-length chord when the very narrow corner band was folded into its neighbor.
        var middle = low + (high - low) * 0.5f;
        var near = float.PositiveInfinity;
        var far = float.NegativeInfinity;
        Vector2 entry = default;
        Vector2 exit = default;
        for (var i = 0; i < contour.Length; i++)
        {
            var start = contour[i];
            var end = contour[(i + 1) % contour.Length];
            if (start.X == end.X || middle < Math.Min(start.X, end.X) || middle > Math.Max(start.X, end.X))
                continue;

            var depth = EdgeDepth(start, end, middle);
            if (depth < near)
            {
                near = depth;
                entry = new Vector2(EdgeDepth(start, end, low), EdgeDepth(start, end, high));
            }
            if (depth > far)
            {
                far = depth;
                exit = new Vector2(EdgeDepth(start, end, low), EdgeDepth(start, end, high));
            }
        }

        return (entry, exit);
    }

    private static float EdgeDepth(Vector2 start, Vector2 end, float offset)
    {
        var fraction = Math.Clamp((offset - start.X) / (end.X - start.X), 0f, 1f);
        return start.Y + (end.Y - start.Y) * fraction;
    }

    // Use the pane's narrowest side as the reference for normal-incidence transmission.
    private static float FindThickness(ReadOnlySpan<Vector2> contour)
    {
        var thickness = float.PositiveInfinity;
        for (var i = 0; i < contour.Length; i++)
        {
            var start = contour[i];
            var edge = contour[(i + 1) % contour.Length] - start;
            var length = edge.Length();
            if (length <= MinBand)
                continue;

            var normal = new Vector2(-edge.Y, edge.X) / length;
            var width = 0f;
            foreach (var point in contour)
                width = Math.Max(width, Math.Abs(Vector2.Dot(point - start, normal)));

            thickness = Math.Min(thickness, width);
        }

        return thickness;
    }

    /// <summary>
    /// Builds the four vertices of a glass projection, with transverse padding for the transmission shader.
    /// </summary>
    public static void ProjectGlassStrip(SunlightGlassStrip strip, Vector2 direction, float farDepth, Span<Vector2> result)
    {
        var across = new Vector2(-direction.Y, direction.X);
        var low = (strip.Beam.ExitOffset - GlassPadding) * across;
        var high = (strip.Beam.EndOffset + GlassPadding) * across;
        result[0] = low + strip.NearDepth * direction;
        result[1] = low + farDepth * direction;
        result[2] = high + farDepth * direction;
        result[3] = high + strip.NearDepth * direction;
    }

    /// <summary>Clips a convex world-space polygon against the receiver's bounds.</summary>
    public static int Clip(ReadOnlySpan<Vector2> polygon, Box2 bounds, Span<Vector2> result, Span<Vector2> scratch)
    {
        if (polygon.IsEmpty)
            return 0;

        var count = ClipSide(polygon, scratch, Vector2.UnitX, bounds.Left);
        count = ClipSide(scratch[..count], result, -Vector2.UnitX, -bounds.Right);
        count = ClipSide(result[..count], scratch, Vector2.UnitY, bounds.Bottom);
        count = ClipSide(scratch[..count], result, -Vector2.UnitY, -bounds.Top);
        return count >= 3 ? count : 0;
    }

    private static int ClipSide(ReadOnlySpan<Vector2> polygon, Span<Vector2> output, Vector2 normal, float offset)
    {
        if (polygon.IsEmpty)
            return 0;

        var previous = polygon[^1];
        var previousDistance = Vector2.Dot(previous, normal) - offset;
        var count = 0;
        foreach (var point in polygon)
        {
            var distance = Vector2.Dot(point, normal) - offset;
            if (distance < 0f && previousDistance > 0f || distance > 0f && previousDistance < 0f)
                output[count++] = Vector2.Lerp(previous, point, previousDistance / (previousDistance - distance));
            if (distance >= 0f)
                output[count++] = point;
            previous = point;
            previousDistance = distance;
        }

        return count;
    }

    /// <summary>
    /// Returns the axis-aligned bounds of a non-empty polygon.
    /// </summary>
    public static Box2 Bounds(ReadOnlySpan<Vector2> polygon)
    {
        var min = polygon[0];
        var max = polygon[0];
        foreach (var vertex in polygon[1..])
        {
            min = Vector2.Min(min, vertex);
            max = Vector2.Max(max, vertex);
        }

        return new Box2(min, max);
    }

    /// <summary>
    /// Returns the depth of the corner farthest along the incoming light direction.
    /// </summary>
    public static float FarDepth(Box2 bounds, Vector2 direction)
    {
        var x = direction.X >= 0f ? bounds.Right : bounds.Left;
        var y = direction.Y >= 0f ? bounds.Top : bounds.Bottom;
        return Vector2.Dot(new Vector2(x, y), direction);
    }

    /// <summary>
    /// Advances a sampled light direction over a bounded interval between server updates.
    /// </summary>
    public static Vector2 PredictDirection(Vector2 direction, Angle angularVelocity, TimeSpan elapsed)
    {
        var rotation = new Angle(angularVelocity.Theta * Math.Clamp(elapsed.TotalSeconds, 0d, 0.22d));
        return rotation.RotateVec(direction);
    }
}
