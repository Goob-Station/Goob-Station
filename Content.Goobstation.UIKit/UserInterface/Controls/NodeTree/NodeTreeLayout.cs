using System.Linq;
using System.Numerics;

namespace Content.Goobstation.UIKit.UserInterface.Controls.NodeTree;

/// <summary>
/// Result of a <see cref="NodeTreeLayout"/> computation.
/// </summary>
/// <param name="NodePositions">
/// Final position of every input node, in the same order as the input. Positions are in grid units —
/// the same units <see cref="NodeTreeView.Spacing"/> scales by — centered around the origin.
/// </param>
/// <param name="EdgeWaypoints">
/// Orthogonal route for every input edge, in the same order as the input and in the same grid units
/// as node positions: a vertical stub at each endpoint's column and horizontal runs through the
/// empty inter-rank bands. Empty for edges the router did not route (same-rank edges, or routes
/// that failed verification).
/// </param>
/// <param name="EdgeSplinePoints">
/// Spline route for every input edge, in the same order as the input and in the same grid units as
/// node positions: the two node centres followed by the dummy nodes the edge was expanded through,
/// so a spline drawn through these points is C1-continuous and passes exactly through every dummy.
/// Empty for edges without a dummy chain (same-rank edges, self-loops, back edges), which are
/// drawn as plain straight lines.
/// </param>
public readonly record struct NodeTreeLayoutResult(
    IReadOnlyList<Vector2> NodePositions,
    IReadOnlyList<IReadOnlyList<Vector2>> EdgeWaypoints,
    IReadOnlyList<IReadOnlyList<Vector2>> EdgeSplinePoints);

/// <summary>
/// Layered (hierarchical) graph drawing in the spirit of graphviz' <c>dot</c> (the Sugiyama framework):
/// network-simplex rank assignment (min-cost-flow potentials, see <see cref="NodeTreeRanking"/>),
/// dummy nodes for edges spanning multiple ranks, median-heuristic
/// crossing minimization, and Brandes–Köpf coordinate assignment. Pure computation with no UI
/// dependencies, so it can be exercised outside the engine.
/// </summary>
public static class NodeTreeLayout
{
    private const int OrderingSweeps = 8;

    /// <summary>Minimum center-to-center distance between two nodes of the same rank, in grid units.</summary>
    private const double NodeGap = 1.0;

    public static NodeTreeLayoutResult Compute(int nodeCount, IReadOnlyList<(int From, int To)> edges)
    {
        var waypoints = new List<IReadOnlyList<Vector2>>(edges.Count);
        var splinePoints = new List<IReadOnlyList<Vector2>>(edges.Count);
        for (var i = 0; i < edges.Count; i++)
        {
            waypoints.Add(Array.Empty<Vector2>());
            splinePoints.Add(Array.Empty<Vector2>());
        }

        if (nodeCount == 0)
            return new NodeTreeLayoutResult(Array.Empty<Vector2>(), waypoints, splinePoints);

        var outgoing = NewListArray(nodeCount);
        for (var i = 0; i < edges.Count; i++)
        {
            var (from, to) = edges[i];
            if (from == to)
                continue; // self-loops carry no hierarchical information

            outgoing[from].Add(i);
        }

        var backEdges = FindBackEdges(nodeCount, edges, outgoing);
        // Rank assignment is a min-cost-flow problem on the graph's constraint network, solved with
        // network simplex (Gansner et al., "A Technique for Drawing Directed Graphs", §2): it
        // minimizes total edge length over all feasible rank assignments instead of stacking every
        // node at the deepest rank its prerequisites allow.
        var ranks = NodeTreeRanking.Assign(nodeCount, edges, backEdges);
        var graph = BuildLayoutGraph(nodeCount, edges, ranks, backEdges);
        var layers = MinimizeCrossings(graph, InitialLayers(graph));
        var xs = AssignCoordinates(graph, layers);

        // Center the result around the origin so NodeTreeView's own centering applies.
        var minX = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        for (var v = 0; v < nodeCount; v++)
        {
            minX = Math.Min(minX, xs[v]);
            maxX = Math.Max(maxX, xs[v]);
        }

        var centerX = (minX + maxX) / 2;
        var centerY = (layers.Count - 1) / 2.0;

        var positions = new Vector2[graph.Count];
        for (var v = 0; v < graph.Count; v++)
            positions[v] = new Vector2((float)(xs[v] - centerX), (float)(graph.Rank[v] - centerY));

        var nodePositions = new Vector2[nodeCount];
        Array.Copy(positions, nodePositions, nodeCount);

        for (var i = 0; i < edges.Count; i++)
        {
            if (graph.Chains[i] is not { Count: > 0 } chain)
                continue;

            var route = new Vector2[chain.Count];
            for (var j = 0; j < chain.Count; j++)
                route[j] = positions[chain[j]];

            waypoints[i] = route;

            // Spline route: the two node centres with the dummy chain in between, so the view can
            // draw one C1-continuous spline through every dummy. Captured before RefineGeometry,
            // which replaces the orthogonal waypoints with channel routes.
            var (splineFrom, splineTo) = edges[i];
            var spline = new Vector2[chain.Count + 2];
            spline[0] = positions[splineFrom];
            for (var j = 0; j < chain.Count; j++)
                spline[j + 1] = positions[chain[j]];
            spline[^1] = positions[splineTo];
            splinePoints[i] = spline;
        }

        // Geometry refinement: route every edge connecting nodes on different ranks as an
        // orthogonal channel route (vertical stubs at the endpoints' columns, horizontal runs
        // through the empty inter-rank bands, clear columns for rank crossings), so all edges
        // share one style. Icon half-extent (40px / 150px spacing = 0.2667 grid units) is
        // hardcoded here to match NodeTreeView's defaults.
        RefineGeometry(nodeCount, edges, positions, waypoints, 0.2667f);

        return new NodeTreeLayoutResult(nodePositions, waypoints, splinePoints);
    }

    /// <summary>
    /// Graphviz-style post-pass over the raw Sugiyama geometry. Ranking and ordering decide where
    /// nodes go; this pass decides how edges are routed between them so no edge segment cuts through
    /// a real node's icon square.
    /// </summary>
    /// <remarks>
    /// Every edge connecting nodes on different ranks is routed the same way, so the tree reads as
    /// one consistent orthogonal style — and the thin diagonal lines that shimmer while the view is
    /// panned or zoomed never appear. Each route is built from three kinds of segments:
    /// <list type="bullet">
    /// <item><description>
    /// Vertical stubs at the endpoint columns. They only ever pass through the source's and target's
    /// own icon bands; same-rank neighbors sit at least <see cref="NodeGap"/> away, which is wider
    /// than the keep-out square (2 * (iconHalfExtent + margin)), so stubs never clip a neighbor.
    /// </description></item>
    /// <item><description>
    /// Horizontal runs through the middle of an inter-rank band. Bands hold no icon squares at all —
    /// icons live on the rank lines and are far smaller than the rank pitch — so runs cannot clip.
    /// </description></item>
    /// <item><description>
    /// One vertical run per crossed rank line, placed at a column <c>x_r</c> chosen clear of every
    /// icon on that rank (nearest such column to the straight line's crossing point, scanned on a
    /// deterministic grid). The run spans exactly one rank's icon band, so that clearance is all it
    /// needs.
    /// </description></item>
    /// </list>
    /// The route is verified against the icon boxes before it is committed. An edge whose route
    /// fails verification, or whose rank crossing has no clear column, keeps its original polyline —
    /// the dummy chain from the layering pass, or the plain straight line.
    /// </remarks>
    private static void RefineGeometry(
        int nodeCount,
        IReadOnlyList<(int From, int To)> edges,
        Vector2[] positions,
        List<IReadOnlyList<Vector2>> waypoints,
        float iconHalfExtent)
    {
        const float Margin = 0.08f; // clearance kept beyond the icon square
        var avoid = iconHalfExtent + Margin;

        // Real nodes grouped into rank rows (sorted by Y) for fast segment-vs-icon queries.
        var rows = new List<(float Y, List<int> Nodes)>();
        foreach (var v in Enumerable.Range(0, nodeCount).OrderBy(v => positions[v].Y).ThenBy(v => positions[v].X))
        {
            var y = positions[v].Y;
            if (rows.Count > 0 && MathF.Abs(rows[^1].Y - y) <= 0.001f)
                rows[^1].Nodes.Add(v);
            else
                rows.Add((y, new List<int> { v }));
        }

        if (rows.Count == 0)
            return;

        var minX = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        for (var v = 0; v < nodeCount; v++)
        {
            minX = MathF.Min(minX, positions[v].X);
            maxX = MathF.Max(maxX, positions[v].X);
        }

        int RankOf(float y)
        {
            for (var r = 0; r < rows.Count; r++)
                if (MathF.Abs(rows[r].Y - y) <= 0.001f)
                    return r;
            return -1;
        }

        // Number of real-node icons (except the edge's own endpoints) the segment a-b cuts through.
        int IconHits(int excludeFrom, int excludeTo, Vector2 a, Vector2 b)
        {
            var loY = MathF.Min(a.Y, b.Y) - avoid;
            var hiY = MathF.Max(a.Y, b.Y) + avoid;
            var hits = 0;
            foreach (var (rowY, nodes) in rows)
            {
                if (rowY < loY)
                    continue;
                if (rowY > hiY)
                    break;
                foreach (var node in nodes)
                {
                    if (node == excludeFrom || node == excludeTo)
                        continue;
                    if (SegmentHitsBox(a, b, positions[node], avoid))
                        hits++;
                }
            }
            return hits;
        }

        bool RouteClears(int from, int to, IReadOnlyList<Vector2> route)
        {
            var previous = positions[from];
            foreach (var point in route)
            {
                if (IconHits(from, to, previous, point) > 0)
                    return false;
                previous = point;
            }
            return IconHits(from, to, previous, positions[to]) == 0;
        }

        // A column is usable for crossing rank r when its keep-out square misses every icon on r.
        bool ColumnClearForRank(int rank, float x)
        {
            foreach (var node in rows[rank].Nodes)
                if (MathF.Abs(positions[node].X - x) < avoid)
                    return false;
            return true;
        }

        // Nearest column to naturalX that is clear for rank r. Two grid resolutions so tight
        // icon pairs (gap below the coarse step) still yield a usable column; ties break toward
        // the smaller x, keeping the choice deterministic. Returns false when no column qualifies.
        bool TryFindCrossingX(int rank, float naturalX, out float x)
        {
            x = naturalX;
            var lo = minX - 1.5f;
            var span = maxX - minX + 3f;
            foreach (var step in new[] { 0.25f, 0.05f })
            {
                var count = (int)MathF.Ceiling(span / step);
                var best = float.NaN;
                var bestDistance = float.MaxValue;
                for (var i = 0; i <= count; i++)
                {
                    var candidate = lo + i * step;
                    if (!ColumnClearForRank(rank, candidate))
                        continue;
                    var distance = MathF.Abs(candidate - naturalX);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = candidate;
                    }
                }
                if (!float.IsNaN(best))
                {
                    x = best;
                    return true;
                }
            }
            return false;
        }

        for (var e = 0; e < edges.Count; e++)
        {
            var (from, to) = edges[e];
            if (from == to)
                continue;

            var a = positions[from];
            var b = positions[to];
            var rankFrom = RankOf(a.Y);
            var rankTo = RankOf(b.Y);
            if (rankFrom < 0 || rankTo < 0 || rankFrom == rankTo)
                continue; // same-rank edges are never clipped by construction

            // Every edge is routed the same way, so the tree reads as one consistent orthogonal
            // style instead of a mix of straight diagonals and channel routes. Thin diagonal lines
            // also shimmer while the view is panned or zoomed — axis-aligned runs do not. Routes
            // that fail verification keep the edge's original polyline.
            var s = MathF.Sign(b.Y - a.Y);
            var direction = MathF.Sign(rankTo - rankFrom);
            var routePoints = new List<Vector2> { new(a.X, a.Y + s * 0.5f) };
            var usable = true;
            for (var rank = rankFrom + direction; rank != rankTo; rank += direction)
            {
                var rankY = rows[rank].Y;
                // Natural crossing column: where the straight line would pass this rank.
                var naturalX = a.X + (b.X - a.X) * (rankY - a.Y) / (b.Y - a.Y);
                if (!TryFindCrossingX(rank, naturalX, out var crossX))
                {
                    usable = false;
                    break;
                }
                // Horizontal into the band on the source side of the rank, then across the rank.
                routePoints.Add(new Vector2(crossX, rankY - s * 0.5f));
                routePoints.Add(new Vector2(crossX, rankY + s * 0.5f));
            }
            if (!usable)
                continue; // no clear column anywhere: keep the original polyline

            // Final approach: horizontal through the band above the target rank, then a stub
            // down onto the target's own icon column.
            routePoints.Add(new Vector2(b.X, b.Y - s * 0.5f));

            if (RouteClears(from, to, routePoints))
                waypoints[e] = routePoints;
        }
    }

    /// <summary>Liang-Barsky slab clip: does segment a-b intersect the axis-aligned box at center?</summary>
    private static bool SegmentHitsBox(Vector2 a, Vector2 b, Vector2 center, float half)
    {
        var tMin = 0f;
        var tMax = 1f;
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;

        if (MathF.Abs(dx) < 1e-6f)
        {
            if (a.X < center.X - half || a.X > center.X + half)
                return false;
        }
        else
        {
            var t1 = (center.X - half - a.X) / dx;
            var t2 = (center.X + half - a.X) / dx;
            if (t1 > t2)
                (t1, t2) = (t2, t1);
            tMin = MathF.Max(tMin, t1);
            tMax = MathF.Min(tMax, t2);
            if (tMin > tMax)
                return false;
        }

        if (MathF.Abs(dy) < 1e-6f)
        {
            if (a.Y < center.Y - half || a.Y > center.Y + half)
                return false;
        }
        else
        {
            var t1 = (center.Y - half - a.Y) / dy;
            var t2 = (center.Y + half - a.Y) / dy;
            if (t1 > t2)
                (t1, t2) = (t2, t1);
            tMin = MathF.Max(tMin, t1);
            tMax = MathF.Min(tMax, t2);
            if (tMin > tMax)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Collects every edge index on a directed path into <paramref name="node"/> — all edges whose
    /// target is the node or one of its transitive prerequisites — into <paramref name="result"/>
    /// when <paramref name="towardNode"/> is set, or every edge leaving the node or one of the techs
    /// it unlocks otherwise. Cycle-safe: each node is visited once.
    /// </summary>
    public static void CollectChainEdgeIndices(IReadOnlyList<(int From, int To)> edges, int node, bool towardNode, HashSet<int> result)
    {
        var visited = new HashSet<int> { node };
        var stack = new Stack<int>();
        stack.Push(node);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            for (var i = 0; i < edges.Count; i++)
            {
                var (from, to) = edges[i];
                if (towardNode ? to != current : from != current)
                    continue;
                result.Add(i);
                var next = towardNode ? from : to;
                if (visited.Add(next))
                    stack.Push(next);
            }
        }
    }

    /// <summary>Allocates an array of <paramref name="length"/> independent, ready-to-use lists.</summary>
    private static List<int>[] NewListArray(int length)
    {
        var array = new List<int>[length];
        for (var i = 0; i < length; i++)
            array[i] = new List<int>();
        return array;
    }

    /// <summary>
    /// Marks edges that close a cycle (DFS back edges) so ranking sees a DAG. The removed edges are
    /// still drawn by the view, just without hierarchical routing.
    /// </summary>
    private static bool[] FindBackEdges(int nodeCount, IReadOnlyList<(int From, int To)> edges, List<int>[] outgoing)
    {
        var backEdges = new bool[edges.Count];
        var color = new byte[nodeCount]; // 0 = unvisited, 1 = on the stack, 2 = finished
        var stack = new Stack<(int Node, int Next)>();

        for (var start = 0; start < nodeCount; start++)
        {
            if (color[start] != 0)
                continue;

            color[start] = 1;
            stack.Push((start, 0));
            while (stack.Count > 0)
            {
                var (node, next) = stack.Peek();
                if (next >= outgoing[node].Count)
                {
                    stack.Pop();
                    color[node] = 2;
                    continue;
                }

                stack.Pop();
                stack.Push((node, next + 1));

                var edge = outgoing[node][next];
                var to = edges[edge].To;
                if (color[to] == 1)
                    backEdges[edge] = true;
                else if (color[to] == 0)
                {
                    color[to] = 1;
                    stack.Push((node, next));
                    stack.Push((to, 0));
                }
            }
        }

        return backEdges;
    }

    /// <summary>
    /// Expands every edge spanning multiple ranks into a chain through one dummy node per intermediate
    /// rank, so all layout edges connect adjacent ranks. Real nodes keep ids <c>0..nodeCount-1</c>;
    /// dummies are appended after them.
    /// </summary>
    private static LayoutGraph BuildLayoutGraph(int nodeCount, IReadOnlyList<(int From, int To)> edges, int[] ranks, bool[] backEdges)
    {
        var layoutEdges = new List<(int From, int To)>(edges.Count);
        var chains = NewListArray(edges.Count);
        var dummyRanks = new List<int>();
        var dummyCount = 0;

        for (var i = 0; i < edges.Count; i++)
        {
            var (from, to) = edges[i];
            if (from == to || backEdges[i])
                continue; // the view draws these as plain straight lines

            var span = ranks[to] - ranks[from];
            if (span <= 1)
            {
                layoutEdges.Add((from, to));
                continue;
            }

            var chain = new List<int>(span - 1);
            var previous = from;
            for (var rank = ranks[from] + 1; rank < ranks[to]; rank++)
            {
                var dummy = nodeCount + dummyCount++;
                chain.Add(dummy);
                dummyRanks.Add(rank);
                layoutEdges.Add((previous, dummy));
                previous = dummy;
            }

            layoutEdges.Add((previous, to));
            chains[i] = chain;
        }

        var count = nodeCount + dummyCount;
        var layoutRank = new int[count];
        for (var v = 0; v < nodeCount; v++)
            layoutRank[v] = ranks[v];
        for (var d = 0; d < dummyCount; d++)
            layoutRank[nodeCount + d] = dummyRanks[d];

        var incoming = NewListArray(count);
        var outgoing = NewListArray(count);
        for (var i = 0; i < layoutEdges.Count; i++)
        {
            var (from, to) = layoutEdges[i];
            outgoing[from].Add(i);
            incoming[to].Add(i);
        }

        return new LayoutGraph(count, layoutRank, incoming, outgoing, layoutEdges, chains);
    }

    private static List<List<int>> InitialLayers(LayoutGraph graph)
    {
        var rankCount = 0;
        foreach (var r in graph.Rank)
            rankCount = Math.Max(rankCount, r + 1);

        var layers = new List<List<int>>(rankCount);
        for (var r = 0; r < rankCount; r++)
            layers.Add(new List<int>());

        for (var v = 0; v < graph.Count; v++)
            layers[graph.Rank[v]].Add(v);

        return layers;
    }

    /// <summary>
    /// Median-heuristic crossing reduction: alternating downward/upward barycentric sweeps, keeping
    /// the ordering with the fewest crossings seen so far.
    /// </summary>
    private static List<List<int>> MinimizeCrossings(LayoutGraph graph, List<List<int>> layers)
    {
        var best = CloneLayers(layers);
        var bestCrossings = CountCrossings(graph, best);

        var current = CloneLayers(layers);
        for (var sweep = 0; sweep < OrderingSweeps; sweep++)
        {
            if (sweep % 2 == 0)
            {
                for (var rank = 1; rank < current.Count; rank++)
                    MedianSort(current, rank, graph, fromBelow: true);
            }
            else
            {
                for (var rank = current.Count - 2; rank >= 0; rank--)
                    MedianSort(current, rank, graph, fromBelow: false);
            }

            var crossings = CountCrossings(graph, current);
            if (crossings >= bestCrossings)
                continue;

            bestCrossings = crossings;
            best = CloneLayers(current);
        }

        return best;
    }

    private static void MedianSort(List<List<int>> layers, int rank, LayoutGraph graph, bool fromBelow)
    {
        var neighborRank = fromBelow ? rank - 1 : rank + 1;
        if (neighborRank < 0 || neighborRank >= layers.Count)
            return;

        var positions = new int[graph.Count];
        var neighborLayer = layers[neighborRank];
        for (var i = 0; i < neighborLayer.Count; i++)
            positions[neighborLayer[i]] = i;

        var layer = layers[rank];
        var bufferSize = 0;
        foreach (var node in layer)
            bufferSize = Math.Max(bufferSize, (fromBelow ? graph.Incoming[node] : graph.Outgoing[node]).Count);

        var buffer = new int[Math.Max(bufferSize, 1)];
        var keys = new double[layer.Count];
        for (var i = 0; i < layer.Count; i++)
        {
            var node = layer[i];
            var count = 0;
            foreach (var edge in fromBelow ? graph.Incoming[node] : graph.Outgoing[node])
            {
                var (from, to) = graph.Edges[edge];
                buffer[count++] = positions[fromBelow ? from : to];
            }

            keys[i] = count > 0 ? Median(buffer.AsSpan(0, count)) : i;
        }

        var sorted = new List<int>(layer.Count);
        foreach (var i in Enumerable.Range(0, layer.Count).OrderBy(index => keys[index]))
            sorted.Add(layer[i]);

        layers[rank] = sorted;
    }

    private static int CountCrossings(LayoutGraph graph, List<List<int>> layers)
    {
        var positions = new int[graph.Count];
        var crossings = 0;

        for (var rank = 0; rank + 1 < layers.Count; rank++)
        {
            for (var i = 0; i < layers[rank].Count; i++)
                positions[layers[rank][i]] = i;
            for (var i = 0; i < layers[rank + 1].Count; i++)
                positions[layers[rank + 1][i]] = i;

            // Layout edges span exactly one rank by construction, so a single filter collects them all.
            var upper = new List<int>();
            var lower = new List<int>();
            foreach (var (from, to) in graph.Edges)
            {
                if (graph.Rank[from] != rank)
                    continue;

                upper.Add(positions[from]);
                lower.Add(positions[to]);
            }

            for (var a = 0; a < upper.Count; a++)
                for (var b = a + 1; b < upper.Count; b++)
                    if ((upper[a] - upper[b]) * (lower[a] - lower[b]) < 0)
                        crossings++;
        }

        return crossings;
    }

    /// <summary>
    /// Brandes–Köpf style coordinate assignment: computes the four orientations — vertical alignment
    /// toward upper or lower neighbors, each compacted left-to-right and right-to-left — and balances
    /// them by averaging. The averaged result stays compact without the drift and edge-stretch that
    /// single-direction median sweeps introduce.
    /// </summary>
    private static double[] AssignCoordinates(LayoutGraph graph, List<List<int>> layers)
    {
        var xs = new double[graph.Count];
        foreach (var up in new[] { true, false })
        {
            var align = VerticalAlignment(graph, layers, up);
            foreach (var left in new[] { true, false })
            {
                var oriented = Compact(graph, layers, align, up, left);
                for (var v = 0; v < graph.Count; v++)
                    xs[v] += oriented[v];
            }
        }

        for (var v = 0; v < graph.Count; v++)
            xs[v] /= 4; // the four orientations

        return xs;
    }

    /// <summary>
    /// One Brandes–Köpf vertical alignment: walking ranks away from the aligned side, every node picks
    /// the median position of its neighbors on the adjacent rank (upper neighbors when
    /// <paramref name="up"/> is set, lower ones otherwise) as its alignment partner. Nodes whose partner
    /// would cross an already-marked alignment are skipped (type-1 conflicts), so aligned edges stay
    /// planar.
    /// </summary>
    private static int[] VerticalAlignment(LayoutGraph graph, List<List<int>> layers, bool up)
    {
        var align = new int[graph.Count];
        Array.Fill(align, -1);

        var positions = new int[graph.Count];
        for (var rank = 0; rank < layers.Count; rank++)
            for (var i = 0; i < layers[rank].Count; i++)
                positions[layers[rank][i]] = i;

        var bufferSize = 0;
        for (var node = 0; node < graph.Count; node++)
            bufferSize = Math.Max(bufferSize, (up ? graph.Incoming[node] : graph.Outgoing[node]).Count);

        var buffer = new int[Math.Max(bufferSize, 1)];
        var markedPositions = new List<int>();
        var ranks = up
            ? Enumerable.Range(1, layers.Count - 1)
            : Enumerable.Range(0, layers.Count - 1).Reverse();
        foreach (var rank in ranks)
        {
            var neighborRank = up ? rank - 1 : rank + 1;
            markedPositions.Clear();
            foreach (var node in layers[rank])
            {
                var count = 0;
                foreach (var edge in up ? graph.Incoming[node] : graph.Outgoing[node])
                {
                    var (from, to) = graph.Edges[edge];
                    var neighbor = up ? from : to;
                    if (graph.Rank[neighbor] == neighborRank)
                        buffer[count++] = positions[neighbor];
                }

                if (count == 0)
                    continue;

                var candidates = buffer.AsSpan(0, count);
                candidates.Sort();
                // Left-of-middle median, as in the Brandes–Köpf alignment rule.
                var medianPosition = candidates[count % 2 == 1 ? count / 2 : count / 2 - 1];

                // Type-1 conflict: nodes are visited in layer order, so aligning with a position left
                // of an already-marked upper endpoint would cross that alignment.
                var crosses = false;
                foreach (var marked in markedPositions)
                    if (marked > medianPosition)
                    {
                        crosses = true;
                        break;
                    }

                if (crosses)
                    continue;

                markedPositions.Add(medianPosition);
                align[node] = layers[neighborRank][medianPosition];
            }
        }

        return align;
    }

    /// <summary>
    /// One Brandes–Köpf horizontal compaction: packs a rank so every node sits at least
    /// <see cref="NodeGap"/> away from its predecessor while keeping its alignment partner, walking
    /// ranks in the <paramref name="up"/> direction and nodes within a rank in the
    /// <paramref name="left"/> direction.
    /// </summary>
    private static double[] Compact(LayoutGraph graph, List<List<int>> layers, int[] align, bool up, bool left)
    {
        var xs = new double[graph.Count];
        var ranks = up
            ? Enumerable.Range(0, layers.Count)
            : Enumerable.Range(0, layers.Count).Reverse();
        foreach (var rank in ranks)
        {
            var layer = layers[rank];
            var previousX = 0.0;
            var hasPrevious = false;
            for (var i = 0; i < layer.Count; i++)
            {
                var node = left ? layer[i] : layer[layer.Count - 1 - i];
                var hasAnchor = align[node] >= 0;
                var anchor = hasAnchor ? xs[align[node]] : 0.0;

                double x;
                if (!hasPrevious)
                    x = anchor;
                else
                {
                    var separation = left ? previousX + NodeGap : previousX - NodeGap;
                    x = hasAnchor
                        ? (left ? Math.Max(separation, anchor) : Math.Min(separation, anchor))
                        : separation;
                }

                xs[node] = x;
                previousX = x;
                hasPrevious = true;
            }
        }

        return xs;
    }

    private static double Median(ReadOnlySpan<int> values)
    {
        var sorted = values.ToArray();
        Array.Sort(sorted);
        return sorted.Length % 2 == 1
            ? sorted[sorted.Length / 2]
            : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2.0;
    }

    private static List<List<int>> CloneLayers(List<List<int>> layers)
    {
        var clone = new List<List<int>>(layers.Count);
        foreach (var layer in layers)
            clone.Add(new List<int>(layer));
        return clone;
    }

    private sealed record LayoutGraph(
        int Count,
        int[] Rank,
        List<int>[] Incoming,
        List<int>[] Outgoing,
        List<(int From, int To)> Edges,
        List<int>[] Chains);
}
