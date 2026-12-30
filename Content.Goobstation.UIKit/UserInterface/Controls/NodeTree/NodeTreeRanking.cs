using System;
using System.Collections.Generic;
using System.Linq;

namespace Content.Goobstation.UIKit.UserInterface.Controls.NodeTree;

/// <summary>
/// Rank (layer) assignment for the technology tree, after Gansner, Koutsofios, North &amp; Vo,
/// "A Technique for Drawing Directed Graphs" (IEEE Transactions on Software Engineering 19(3),
/// 1993), section 2 "Rank Assignment". Ranks are the node potentials of a min-cost-flow problem
/// on a network built from the graph: one constraint edge per ordering edge (rank(v) - rank(u)
/// >= 1) plus zero-length temporary edges through virtual terminals Smin/Smax for nodes without
/// real prerequisites or dependents. The network simplex algorithm drives the potentials to the
/// feasible assignment that minimizes total edge length, which — unlike a plain longest-path
/// pass — pulls nodes with several prerequisite tiers toward their in-edges instead of stacking
/// everything at the deepest possible rank, shortening the long detour chains the routing pass
/// has to thread between ranks.
/// <para>
/// The result is compressed to dense ranks (0..K-1) so the coordinate pass sees exactly the
/// input it always has. If simplex ever fails to produce a feasible assignment (it should not —
/// the constraint network is a DAG and the algorithm is exact), <see cref="Assign"/> falls back
/// to a Kahn longest-path ranking, which is always feasible but ignores the length objective.
/// </para>
/// </summary>
internal static class NodeTreeRanking
{
    /// <summary>
    /// Pivot budget. Real graphs converge in a few dozen pivots; the cap only guards against a
    /// hypothetical cycling bug so a layout can never hang the UI thread.
    /// </summary>
    private const int MaxPivots = 65536;

    /// <summary>
    /// Assigns a dense, feasible rank to every node: rank(v) >= rank(u) + 1 for every ordering
    /// edge u -> v (self-loops and DFS back edges carry no ordering information and are skipped),
    /// minimizing total edge length over all feasible assignments.
    /// </summary>
    public static int[] Assign(int nodeCount, IReadOnlyList<(int From, int To)> edges, bool[] backEdges)
    {
        var ranks = Simplex(nodeCount, edges, backEdges);
        return ranks ?? LongestPath(nodeCount, edges, backEdges);
    }

    // ------------------------------------------------------------------ simplex ----

    private static int[]? Simplex(int nodeCount, IReadOnlyList<(int From, int To)> edges, bool[] backEdges)
    {
        // Network nodes: real nodes 0..nodeCount-1 plus virtual terminals Smin/Smax. Every real
        // node gets a temporary zero-length edge from Smin (no real prerequisite) or to Smax (no
        // real dependent), which keeps the network connected and every potential well-defined.
        var smin = nodeCount;
        var smax = nodeCount + 1;
        var n = nodeCount + 2;

        var tail = new List<int>();
        var head = new List<int>();
        var minLen = new List<int>();
        var hasIn = new bool[n];
        var hasOut = new bool[n];
        for (var i = 0; i < edges.Count; i++)
        {
            if (backEdges[i])
                continue;
            var (from, to) = edges[i];
            if (from == to)
                continue;
            tail.Add(from);
            head.Add(to);
            minLen.Add(1);
            hasOut[from] = true;
            hasIn[to] = true;
        }
        // Real edges come first, temporary terminal edges after. Only real edges contribute to the
        // objective (total edge length), so the cut values below weight them alone: a temporary
        // edge with weight 1 would charge a source lift exactly what its real in-edges save.
        var realEdgeCount = tail.Count;
        for (var v = 0; v < nodeCount; v++)
        {
            if (!hasIn[v])
            {
                tail.Add(smin);
                head.Add(v);
                minLen.Add(0);
                hasOut[smin] = true;
                hasIn[v] = true;
            }
            if (!hasOut[v])
            {
                tail.Add(v);
                head.Add(smax);
                minLen.Add(0);
                hasOut[v] = true;
                hasIn[smax] = true;
            }
        }
        var m = tail.Count;

        var adj = new List<int>[n];
        for (var i = 0; i < n; i++)
            adj[i] = new List<int>();
        for (var e = 0; e < m; e++)
        {
            adj[tail[e]].Add(e);
            adj[head[e]].Add(e);
        }

        var rank = new int[n];

        // Phase 0 — initial feasible potentials. Back edges are gone, so the constraint network
        // is a DAG (the temporary edges only touch the terminals) and a topological sweep gives
        // potentials satisfying every constraint.
        if (!InitialPotentials(n, adj, tail, head, minLen, rank))
            return null;

        // Phase 1 — tight tree: spanning tree of the tight edges reachable from Smin.
        var inTree = new bool[m];
        var inTreeSet = new bool[n];
        var treeEdges = new List<int>();
        var treeNodes = new List<int> { smin };
        inTreeSet[smin] = true;

        var stack = new Stack<int>();
        stack.Push(smin);
        while (stack.Count > 0)
        {
            var v = stack.Pop();
            foreach (var e in adj[v])
            {
                var other = tail[e] == v ? head[e] : tail[e];
                if (inTreeSet[other])
                    continue;
                if (rank[head[e]] - rank[tail[e]] != minLen[e])
                    continue; // not tight
                inTreeSet[other] = true;
                treeNodes.Add(other);
                inTree[e] = true;
                treeEdges.Add(e);
                stack.Push(other);
            }
        }

        // Phase 2 — grow to a spanning tree: repeatedly add the crossing non-tree edge of minimum
        // slack, shifting the tree side it touches so the edge becomes tight. Tree -> outside
        // edges grow, outside -> tree edges shrink by exactly their slack (>= the chosen minimum),
        // so feasibility survives and every tree edge stays tight.
        while (treeEdges.Count < n - 1)
        {
            var best = -1;
            var bestSlack = int.MaxValue;
            foreach (var v in treeNodes)
                foreach (var e in adj[v])
                {
                    if (inTree[e])
                        continue;
                    var other = tail[e] == v ? head[e] : tail[e];
                    if (inTreeSet[other])
                        continue;
                    var slack = rank[head[e]] - rank[tail[e]] - minLen[e];
                    if (slack < bestSlack)
                    {
                        bestSlack = slack;
                        best = e;
                    }
                }
            if (best < 0)
                return null; // unreachable on a connected network

            var delta = inTreeSet[tail[best]] ? bestSlack : -bestSlack;
            foreach (var v in treeNodes)
                rank[v] += delta;
            inTree[best] = true;
            treeEdges.Add(best);
            var fresh = inTreeSet[tail[best]] ? head[best] : tail[best];
            inTreeSet[fresh] = true;
            treeNodes.Add(fresh);
        }

        // Pivots — exchange tree edges until no cut has a negative value (optimality). A tree
        // edge's cut value is W(tail side -> head side) - W(head side -> tail side); when it is
        // negative, shifting the head-side component up by the minimum slack over head -> tail
        // edges shortens more weight than it lengthens, and the edge that becomes tight replaces
        // the leaving edge in the tree.
        var cursor = 0;
        for (var pivot = 0; ; pivot++)
        {
            if (pivot >= MaxPivots)
                return null;

            // Root the tree at Smin; parent[] and subtree sums turn every tree edge's cut value
            // into +-netSub[child].
            var tadj = new List<(int Edge, int Other)>[n];
            for (var i = 0; i < n; i++)
                tadj[i] = new List<(int, int)>();
            foreach (var e in treeEdges)
            {
                tadj[tail[e]].Add((e, head[e]));
                tadj[head[e]].Add((e, tail[e]));
            }

            var parent = new int[n];
            var order = new List<int>(n); // preorder: parents before children
            parent[smin] = -1;
            var seen = new bool[n];
            seen[smin] = true;
            stack.Clear();
            stack.Push(smin);
            while (stack.Count > 0)
            {
                var v = stack.Pop();
                order.Add(v);
                foreach (var (e, other) in tadj[v])
                {
                    if (seen[other])
                        continue;
                    seen[other] = true;
                    parent[other] = v;
                    stack.Push(other);
                }
            }

            // netSub[v] = (edges leaving subtree(v)) - (edges entering subtree(v)); summing node
            // degrees cancels every internal edge, so the recurrence below is exact.
            var netSub = new int[n];
            for (var e = 0; e < realEdgeCount; e++)
            {
                netSub[tail[e]]++;
                netSub[head[e]]--;
            }
            for (var i = order.Count - 1; i >= 1; i--)
            {
                var v = order[i];
                netSub[parent[v]] += netSub[v];
            }

            // Leaving edge: first tree edge with a negative cut value, scanned cyclically from the
            // previous position (the paper's Fig. 6 heuristic — fewer pivots, same result).
            var leaving = -1;
            for (var k = 0; k < treeEdges.Count; k++)
            {
                var idx = (cursor + k) % treeEdges.Count;
                var e = treeEdges[idx];
                var cut = parent[head[e]] == tail[e]
                    ? -netSub[head[e]] // parent -> child edge
                    : netSub[tail[e]]; // child -> parent edge
                if (cut < 0)
                {
                    leaving = idx;
                    break;
                }
            }
            if (leaving < 0)
                break; // optimal

            var leavingEdge = treeEdges[leaving];

            // The cut splits the tree into the component holding the edge's head and the component
            // holding its tail.
            var headComp = new bool[n];
            headComp[head[leavingEdge]] = true;
            stack.Clear();
            stack.Push(head[leavingEdge]);
            while (stack.Count > 0)
            {
                var v = stack.Pop();
                foreach (var (e, other) in tadj[v])
                {
                    if (e == leavingEdge || headComp[other])
                        continue;
                    headComp[other] = true;
                    stack.Push(other);
                }
            }

            // Entering edge: the head -> tail edge of minimum slack — the one that becomes tight
            // first when the head side shifts up. A negative cut value guarantees at least one
            // such edge exists (more weight crosses head -> tail than tail -> head).
            var entering = -1;
            var delta = int.MaxValue;
            for (var e = 0; e < m; e++)
            {
                if (!headComp[tail[e]] || headComp[head[e]])
                    continue;
                var slack = rank[head[e]] - rank[tail[e]] - minLen[e];
                if (slack < delta)
                {
                    delta = slack;
                    entering = e;
                }
            }
            if (entering < 0)
                return null; // unreachable given the negative cut value

            for (var v = 0; v < n; v++)
                if (headComp[v])
                    rank[v] += delta;

            inTree[leavingEdge] = false;
            treeEdges.RemoveAt(leaving);
            inTree[entering] = true;
            treeEdges.Add(entering);
            cursor = Math.Min(cursor, treeEdges.Count - 1);
        }

        // Extract the real ranks, normalize to min 0, validate, and compress to dense 0..K-1.
        var real = new int[nodeCount];
        var min = int.MaxValue;
        for (var v = 0; v < nodeCount; v++)
        {
            real[v] = rank[v];
            min = Math.Min(min, real[v]);
        }
        for (var v = 0; v < nodeCount; v++)
            real[v] -= min;

        for (var i = 0; i < edges.Count; i++)
        {
            if (backEdges[i])
                continue;
            var (from, to) = edges[i];
            if (from == to)
                continue;
            if (real[to] < real[from] + 1)
                return null; // infeasible — fall back rather than draw a violated ranking
        }

        var sorted = real.Distinct().OrderBy(x => x).ToList();
        var dense = new int[nodeCount];
        for (var v = 0; v < nodeCount; v++)
            dense[v] = sorted.IndexOf(real[v]);
        return dense;
    }

    /// <summary>
    /// Kahn topological sweep: rank(v) = max(rank(u) + minLen(u -> v)) over the network's edges.
    /// Returns false if the network is not a DAG (it always is once back edges are removed).
    /// </summary>
    private static bool InitialPotentials(int n, List<int>[] adj, List<int> tail, List<int> head, List<int> minLen, int[] rank)
    {
        var indeg = new int[n];
        for (var e = 0; e < tail.Count; e++)
            indeg[head[e]]++;

        var queue = new Queue<int>();
        for (var v = 0; v < n; v++)
            if (indeg[v] == 0)
                queue.Enqueue(v);

        var processed = 0;
        while (queue.Count > 0)
        {
            var v = queue.Dequeue();
            processed++;
            foreach (var e in adj[v])
            {
                var w = head[e];
                rank[w] = Math.Max(rank[w], rank[v] + minLen[e]);
                if (--indeg[w] == 0)
                    queue.Enqueue(w);
            }
        }
        return processed == n;
    }

    /// <summary>
    /// Fallback ranking: Kahn longest path over the acyclic remainder — every node at the
    /// shallowest rank that satisfies all constraints. Always feasible; ignores total length.
    /// </summary>
    private static int[] LongestPath(int nodeCount, IReadOnlyList<(int From, int To)> edges, bool[] backEdges)
    {
        var outgoing = new List<int>[nodeCount];
        for (var i = 0; i < nodeCount; i++)
            outgoing[i] = new List<int>();
        var indegree = new int[nodeCount];
        for (var i = 0; i < edges.Count; i++)
        {
            if (backEdges[i])
                continue;
            var (from, to) = edges[i];
            if (from == to)
                continue;
            outgoing[from].Add(to);
            indegree[to]++;
        }

        var ranks = new int[nodeCount];
        var queue = new Queue<int>();
        for (var v = 0; v < nodeCount; v++)
            if (indegree[v] == 0)
                queue.Enqueue(v);

        var processed = 0;
        while (queue.Count > 0)
        {
            var v = queue.Dequeue();
            processed++;
            foreach (var w in outgoing[v])
            {
                ranks[w] = Math.Max(ranks[w], ranks[v] + 1);
                if (--indegree[w] == 0)
                    queue.Enqueue(w);
            }
        }

        if (processed < nodeCount)
        {
            // Unreachable once back edges are removed (the remainder is acyclic); kept as a
            // safety net so a cyclic input can never leave ranks half-assigned.
            Array.Clear(ranks, 0, ranks.Length);
        }
        return ranks;
    }
}