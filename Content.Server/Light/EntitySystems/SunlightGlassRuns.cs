// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Shared.Light;

namespace Content.Server.Light.EntitySystems;

/// <summary>Coalesces touching rectangles of identical glass along a facade.</summary>
internal static class SunlightGlassRuns
{
    private const float JoinTolerance = 0.001f;

    // Remove fixture seams from matching facade panes while preserving different tints and separate layers.
    internal static SunlightProjectionPolygon[] Join(List<SunlightProjectionPolygon> contours)
    {
        var panes = new List<Pane>();
        var result = new List<SunlightProjectionPolygon>(contours.Count);
        foreach (var contour in contours)
        {
            if (contour.Transmission == Color.Black || !TryFindRectangle(contour.Points, out var bounds))
            {
                result.Add(contour);
                continue;
            }

            panes.Add(new Pane(bounds, contour));
        }

        MergeAlong(panes, vertical: true);
        MergeAlong(panes, vertical: false);
        foreach (var pane in panes)
        {
            if (!pane.Joined)
            {
                result.Add(pane.Contour);
                continue;
            }

            var box = pane.Bounds;
            result.Add(new SunlightProjectionPolygon(
                [new(box.Left, box.Bottom), new(box.Right, box.Bottom), new(box.Right, box.Top), new(box.Left, box.Top)],
                pane.Contour.Transmission));
        }

        return result.ToArray();
    }

    // Keep irregular contours intact so merging cannot invent missing glass.
    private static bool TryFindRectangle(Vector2[] points, out Box2 bounds)
    {
        bounds = default;
        if (points.Length != 4)
            return false;

        bounds = SunlightProjectionGeometry.Bounds(points);
        if (bounds.Width <= JoinTolerance || bounds.Height <= JoinTolerance)
            return false;

        var corners = 0;
        foreach (var point in points)
        {
            var x = Math.Abs(point.X - bounds.Left) <= JoinTolerance ? 0 :
                Math.Abs(point.X - bounds.Right) <= JoinTolerance ? 1 : -1;
            var y = Math.Abs(point.Y - bounds.Bottom) <= JoinTolerance ? 0 :
                Math.Abs(point.Y - bounds.Top) <= JoinTolerance ? 1 : -1;
            if (x < 0 || y < 0)
                return false;

            corners |= 1 << (x + 2 * y);
        }

        return corners == 15;
    }

    private static void MergeAlong(List<Pane> panes, bool vertical)
    {
        if (panes.Count < 2)
            return;

        panes.Sort(vertical ? CompareVertical : CompareHorizontal);
        var written = 0;
        for (var i = 0; i < panes.Count; i++)
        {
            var pane = panes[i];
            if (written != 0 && TryJoin(panes[written - 1], pane, vertical, out var joint))
                panes[written - 1] = joint;
            else
                panes[written++] = pane;
        }

        panes.RemoveRange(written, panes.Count - written);
    }

    private static bool TryJoin(Pane first, Pane second, bool vertical, out Pane joint)
    {
        joint = default;
        if (first.Contour.Transmission != second.Contour.Transmission)
            return false;

        var a = GetLane(first.Bounds, vertical);
        var b = GetLane(second.Bounds, vertical);
        // Do not join across the thin axis. This would combine separate layers of a facade.
        if (a.Length + JoinTolerance < a.Width || b.Length + JoinTolerance < b.Width
            || Math.Abs(a.NearSide - b.NearSide) > JoinTolerance
            || Math.Abs(a.FarSide - b.FarSide) > JoinTolerance
            || Math.Abs(a.End - b.Start) > JoinTolerance)
            return false;

        var bounds = vertical
            ? new Box2(a.NearSide, a.Start, a.FarSide, b.End)
            : new Box2(a.Start, a.NearSide, b.End, a.FarSide);
        joint = first with { Bounds = bounds, Joined = true };
        return true;
    }

    private static int CompareVertical(Pane a, Pane b) => Compare(a, b, true);
    private static int CompareHorizontal(Pane a, Pane b) => Compare(a, b, false);

    private static int Compare(Pane a, Pane b, bool vertical)
    {
        var tint = a.Contour.Transmission.ToArgb().CompareTo(b.Contour.Transmission.ToArgb());
        if (tint != 0)
            return tint;

        var left = GetLane(a.Bounds, vertical);
        var right = GetLane(b.Bounds, vertical);
        var first = GridLine(left.NearSide).CompareTo(GridLine(right.NearSide));
        if (first != 0)
            return first;

        var last = GridLine(left.FarSide).CompareTo(GridLine(right.FarSide));
        return last != 0 ? last : left.Start.CompareTo(right.Start);
    }

    private static float GridLine(float value) => MathF.Round(value / JoinTolerance);

    private static Lane GetLane(Box2 box, bool vertical)
    {
        return vertical
            ? new Lane(box.Left, box.Right, box.Bottom, box.Top)
            : new Lane(box.Bottom, box.Top, box.Left, box.Right);
    }

    private readonly record struct Pane(Box2 Bounds, SunlightProjectionPolygon Contour, bool Joined = false);

    private readonly record struct Lane(float NearSide, float FarSide, float Start, float End)
    {
        public float Width => FarSide - NearSide;
        public float Length => End - Start;
    }
}
