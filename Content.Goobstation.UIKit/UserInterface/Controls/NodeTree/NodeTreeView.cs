using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.UIKit.UserInterface.Controls.NodeTree;

public sealed class NodeTreeView : Control
{
    public float Spacing { get; set; } = 150f;
    public Vector2 NodeSize { get; set; } = new(80, 80);
    public float MinZoom { get; set; } = 0.5f;
    public float MaxZoom { get; set; } = 2f;
    public float ZoomStep { get; set; } = 0.125f;
    public float EdgeThickness { get; set; } = 2f;
    public Color EdgeColor { get; set; } = Color.White;
    public Vector2 Home { get; set; }

    /// <summary>
    /// Node whose dependency chains get highlighted: the prerequisite chain — every edge on a path
    /// into the node, i.e. everything that must be unlocked first — and, when
    /// <see cref="HighlightDependents"/> is set, the chain of nodes the highlighted node unlocks.
    /// Null highlights nothing. Highlighted edges are drawn last, so no other line covers them.
    /// </summary>
    public Control? HighlightedNode
    {
        get => _highlightedNode;
        set
        {
            if (ReferenceEquals(_highlightedNode, value))
                return;
            _highlightedNode = value;
            _highlightDirty = true;
        }
    }

    /// <summary>Whether the prerequisite chain of <see cref="HighlightedNode"/> is highlighted.</summary>
    public bool HighlightPrerequisites
    {
        get => _highlightPrerequisites;
        set
        {
            _highlightPrerequisites = value;
            _highlightDirty = true;
        }
    }

    /// <summary>Whether the chain of nodes <see cref="HighlightedNode"/> unlocks is highlighted.</summary>
    public bool HighlightDependents
    {
        get => _highlightDependents;
        set
        {
            _highlightDependents = value;
            _highlightDirty = true;
        }
    }

    /// <summary>Color of highlighted prerequisite edges.</summary>
    public Color PrerequisiteHighlightColor { get; set; } = Color.FromHex("#ffd700");

    /// <summary>Color of highlighted "unlocks" edges.</summary>
    public Color DependentHighlightColor { get; set; } = Color.FromHex("#4fc3f7");

    /// <summary>Thickness of highlighted edges as a multiple of <see cref="EdgeThickness"/>.</summary>
    public float HighlightThicknessScale { get; set; } = 1.75f;

    public float Zoom => _zoom;

    private readonly Dictionary<Control, Placement> _placements = new();
    private readonly List<NodeTreeEdge> _edges = new();
    private Vector2 _pan;
    private float _zoom = 1.0f;
    private Control? _highlightedNode;
    private bool _highlightPrerequisites = true;
    private bool _highlightDependents = true;
    private bool _highlightDirty = true;
    private readonly HashSet<NodeTreeEdge> _prereqEdges = new();
    private readonly HashSet<NodeTreeEdge> _dependentEdges = new();

    // Reusable vertex buffers for the edge-curve ribbon: stackalloc (localloc) does not pass the
    // content sandbox's IL verification, so per-control buffers are used instead. The point buffer
    // is sized for the maximum sampled segment count (NodeTreeCurves.MaxSegments); the ribbon
    // buffer for six vertices per segment; the waypoint buffer for the longest spline chain.
    // Ribbon vertices carry the anti-aliasing encoding in their UVs (see tech_tree_edge.swsl):
    // UV.x is the signed distance from the curve axis in pixels, UV.y the intended stroke
    // half-width in pixels.
    private readonly Vector2[] _curvePoints = new Vector2[NodeTreeCurves.MaxSegments + 1];
    private readonly DrawVertexUV2DColor[] _curveQuads = new DrawVertexUV2DColor[NodeTreeCurves.MaxSegments * 6];
    private readonly Vector2[] _edgePath = new Vector2[MaxEdgePathPoints];

    // Pixel distance of the spline's phantom end knots beyond the end waypoints: BuildEdgePath
    // derives it from NodeTreeCurves.EndpointBendRatio and the current scale, so every edge
    // leaves/enters its nodes with a slight vertical bend (the bezier-like S). It lives in the
    // path's own pixel space, which keeps the bend identical at every zoom and UIScale.
    private float _edgeBend;

    // Upper bound on the waypoints of one edge's spline: the two real endpoints plus at most
    // one dummy per rank the edge spans. Rank counts are bounded by the graph itself; this
    // generous ceiling keeps the buffer fixed (no per-frame allocation) for any real tree.
    private const int MaxEdgePathPoints = 64;
    private bool _dragging;

    // Shared immutable instance of the anti-aliased edge shader (TechTreeEdge); resolved once per
    // control because the shader has no per-view parameters.
    private static readonly ProtoId<ShaderPrototype> EdgeShader = "TechTreeEdge";
    private readonly ShaderInstance _edgeShader;

    public NodeTreeView()
    {
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
        _edgeShader = IoCManager.Resolve<IPrototypeManager>().Index(EdgeShader).Instance();
    }

    public void AddNode(Control node, Vector2 position)
    {
        _placements[node] = new Placement(position, true, false);
        AddChild(node);
    }

    /// <summary>
    /// Adds a node whose position is computed later by <see cref="AutoLayout"/> from the edge graph,
    /// instead of being placed manually.
    /// </summary>
    public void AddNode(Control node)
    {
        _placements[node] = new Placement(Vector2.Zero, true, true);
        AddChild(node);
    }

    public void AddDecoration(Control control, Vector2 position)
    {
        _placements[control] = new Placement(position, false, false);
        AddChild(control);
    }

    public NodeTreeEdge AddEdge(Control from, Control to)
    {
        var edge = new NodeTreeEdge(from, to) { Color = EdgeColor };
        _edges.Add(edge);
        _highlightDirty = true;
        return edge;
    }

    /// <summary>
    /// Computes positions for every auto-placed node from the edge graph, in the spirit of graphviz'
    /// <c>dot</c>: nodes are layered by dependency depth, edges spanning multiple ranks are routed
    /// through dummy nodes, and crossings are minimized. Nodes added with an explicit position keep
    /// theirs. Call once after all nodes and edges have been added.
    /// </summary>
    public void AutoLayout()
    {
        var autoNodes = new List<Control>();
        foreach (var child in Children)
        {
            if (_placements.TryGetValue(child, out var placement) && placement.Auto)
                autoNodes.Add(child);
        }

        if (autoNodes.Count == 0)
            return;

        var index = new Dictionary<Control, int>(autoNodes.Count);
        for (var i = 0; i < autoNodes.Count; i++)
            index[autoNodes[i]] = i;

        // Edges touching non-auto controls (decorations) fall back to plain straight lines.
        var graphEdges = new List<(int From, int To)>(_edges.Count);
        var edgeGraphIndex = new int[_edges.Count];
        for (var i = 0; i < _edges.Count; i++)
        {
            var edge = _edges[i];
            if (index.TryGetValue(edge.From, out var from) && index.TryGetValue(edge.To, out var to))
            {
                edgeGraphIndex[i] = graphEdges.Count;
                graphEdges.Add((from, to));
            }
            else
                edgeGraphIndex[i] = -1;
        }

        var result = NodeTreeLayout.Compute(autoNodes.Count, graphEdges);

        for (var i = 0; i < autoNodes.Count; i++)
            _placements[autoNodes[i]] = new Placement(result.NodePositions[i], true, true);

        for (var i = 0; i < _edges.Count; i++)
        {
            var graphIndex = edgeGraphIndex[i];
            _edges[i].Waypoints = graphIndex >= 0 ? result.EdgeWaypoints[graphIndex] : null;
            _edges[i].SplinePoints = graphIndex >= 0 ? result.EdgeSplinePoints[graphIndex] : null;
        }

        InvalidateMeasure();
        InvalidateArrange();
    }

    /// <summary>
    /// Rebuilds the highlighted edge sets from <see cref="HighlightedNode"/>: the prerequisite chain
    /// (every edge on a path into the node) and the unlock chain (every edge on a path out of it).
    /// The graph is a couple of hundred edges at most, so the straightforward scan per node is plenty.
    /// </summary>
    private void RecomputeHighlight()
    {
        _highlightDirty = false;
        _prereqEdges.Clear();
        _dependentEdges.Clear();

        var node = _highlightedNode;
        if (node is null)
            return;

        var nodeIndex = new Dictionary<Control, int>();
        var pairs = new List<(int From, int To)>(_edges.Count);
        foreach (var edge in _edges)
        {
            if (!nodeIndex.TryGetValue(edge.From, out var from))
                nodeIndex[edge.From] = from = nodeIndex.Count;
            if (!nodeIndex.TryGetValue(edge.To, out var to))
                nodeIndex[edge.To] = to = nodeIndex.Count;
            pairs.Add((from, to));
        }

        if (!nodeIndex.TryGetValue(node, out var nodeIdx))
            return; // a node without edges has no chain to highlight

        if (_highlightPrerequisites)
        {
            var indices = new HashSet<int>();
            NodeTreeLayout.CollectChainEdgeIndices(pairs, nodeIdx, towardNode: true, result: indices);
            foreach (var i in indices)
                _prereqEdges.Add(_edges[i]);
        }

        if (_highlightDependents)
        {
            var indices = new HashSet<int>();
            NodeTreeLayout.CollectChainEdgeIndices(pairs, nodeIdx, towardNode: false, result: indices);
            foreach (var i in indices)
                _dependentEdges.Add(_edges[i]);
        }
    }

    public void Clear()
    {
        _edges.Clear();
        _placements.Clear();
        _highlightedNode = null;
        _highlightDirty = true;
        _prereqEdges.Clear();
        _dependentEdges.Clear();
        RemoveAllChildren();
    }

    public void Recenter()
    {
        _pan = -Home * Spacing * _zoom;
        InvalidateArrange();
    }

    protected override void ChildRemoved(Control child)
    {
        base.ChildRemoved(child);

        _placements.Remove(child);
        _edges.RemoveAll(e => e.From == child || e.To == child);
        if (ReferenceEquals(_highlightedNode, child))
            _highlightedNode = null;
        _highlightDirty = true;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var nodeSize = NodeSize * _zoom;
        foreach (var child in Children)
        {
            var scaled = _placements.TryGetValue(child, out var placement) && placement.Scaled;
            child.Measure(scaled ? nodeSize : new Vector2(float.PositiveInfinity, float.PositiveInfinity));
        }

        return Vector2.Zero;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        var origin = finalSize / 2 + _pan;
        var nodeSize = NodeSize * _zoom;
        foreach (var child in Children)
        {
            if (!_placements.TryGetValue(child, out var placement))
            {
                child.Arrange(UIBox2.FromDimensions(Vector2.Zero, child.DesiredSize));
                continue;
            }

            var size = placement.Scaled ? nodeSize : child.DesiredSize;
            var center = origin + placement.Position * Spacing * _zoom;
            child.Arrange(UIBox2.FromDimensions(center - size / 2, size));
        }

        return finalSize;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (_highlightDirty)
            RecomputeHighlight();

        var thickness = MathF.Max(1f, EdgeThickness * UIScale * _zoom);
        var highlightThickness = MathF.Max(thickness, thickness * HighlightThicknessScale);
        // Two passes: regular edges first, highlighted chains last, so no other line can draw over
        // the highlight. Edges are drawn with the TechTreeEdge shader, which fades the ribbon's
        // outer half pixel out (anti-aliasing); the previously bound shader is restored after.
        var oldShader = handle.GetShader();
        handle.UseShader(_edgeShader);
        for (var pass = 0; pass < 2; pass++)
        {
            foreach (var edge in _edges)
            {
                if (!edge.From.Visible || !edge.To.Visible)
                    continue;

                var prereq = _prereqEdges.Contains(edge);
                var dependent = !prereq && _dependentEdges.Contains(edge);
                var highlighted = prereq || dependent;
                if ((pass == 1) != highlighted)
                    continue;

                var color = prereq
                    ? PrerequisiteHighlightColor
                    : dependent ? DependentHighlightColor : edge.Color;
                var width = highlighted ? highlightThickness : thickness;

                // Every edge is one Catmull-Rom spline through its layout waypoints
                // (NodeTreeCurves): the two node centres plus every dummy node the edge was
                // expanded through, so long edges follow the layering pass' routing exactly and
                // stay C1-continuous. Edges without a dummy chain (same-rank, back edges) are
                // two-point paths. The spline's phantom end knots sit a fraction of a grid cell
                // beyond the end centres (NodeTreeCurves.EndpointBendRatio), which bends every
                // edge gently like the bezier curves it replaced; an edge that is vertical
                // end-to-end stays straight — there the phantom knots are collinear.
                var pathCount = BuildEdgePath(edge);
                DrawEdgeCurve(handle, _edgePath.AsSpan(0, pathCount), width, color);
            }
        }
        handle.UseShader(oldShader);
    }

    private static Vector2 PixelCenter(Control control)
    {
        return (Vector2) control.PixelPosition + (Vector2) control.PixelSize / 2;
    }

    /// <summary>
    /// Fills <see cref="_edgePath"/> with one edge's spline waypoints in real-pixel space (the
    /// space <see cref="Draw"/>'s handle works in): the layout's grid-space route (the two node
    /// centres plus the dummy nodes the edge was expanded through) scaled by <see cref="Spacing"/>
    /// and <see cref="_zoom"/>, shifted to the view's origin and converted from virtual pixels by
    /// <see cref="UIScale"/> — the transform <see cref="ArrangeOverride"/> applies to the nodes,
    /// plus the pixel conversion <see cref="PixelCenter"/> gets for free, so the spline's
    /// endpoints land on the node centres. Edges the layout did not route (no dummy chain:
    /// same-rank, back edges, decorations) get the plain two-point path between the node centres.
    /// The phantom-knot bend offset (_edgeBend) is derived from the same scale here, so
    /// DrawEdgeCurve's curve shape stays identical at every zoom and UIScale.
    /// Returns the number of waypoints written.
    /// </summary>
    private int BuildEdgePath(NodeTreeEdge edge)
    {
        // Draw runs in real-pixel space (the engine's docs: drawing "is also done in pixel
        // space"), while Size/Spacing/_pan are virtual pixels; apply UIScale — the same
        // conversion PixelPosition applies — or the spline drifts off the nodes whenever
        // UIScale != 1, drifting further the more the view is panned.
        var uiScale = UIScale;
        var scale = Spacing * _zoom * uiScale;
        // The phantom-knot bend is derived from the same scale, so how far the curve's ends bend
        // is identical at every zoom and UIScale (see _edgeBend).
        _edgeBend = NodeTreeCurves.EndpointBendRatio * scale;

        var waypoints = edge.SplinePoints;
        if (waypoints is null || waypoints.Count < 2)
        {
            _edgePath[0] = PixelCenter(edge.From);
            _edgePath[1] = PixelCenter(edge.To);
            return 2;
        }

        var origin = (Size / 2 + _pan) * uiScale;
        var count = Math.Min(waypoints.Count, MaxEdgePathPoints);
        for (var i = 0; i < count; i++)
            _edgePath[i] = origin + waypoints[i] * scale;
        return count;
    }

    /// <summary>
    /// Draws one edge as a Catmull-Rom spline ribbon: samples the spline through <paramref name="path"/>
    /// (see <see cref="NodeTreeCurves"/>) into a triangle list whose vertices are offset from the
    /// curve by the half-width along the per-sample normal. Consecutive segments share their sample
    /// points exactly, so the stroke has no segment seams at any zoom, and the whole edge is a
    /// single draw call. The ribbon geometry is half a pixel wider than the stroke on each side and
    /// every vertex carries its signed distance from the curve axis in UV.x, so the TechTreeEdge
    /// shader fades the outer half pixel out instead of ending the stroke in a hard, pixel-snapped
    /// cutoff.
    /// </summary>
    private void DrawEdgeCurve(DrawingHandleScreen handle, ReadOnlySpan<Vector2> path, float thickness, Color color)
    {
        var segments = NodeTreeCurves.SegmentCount(path);
        var points = _curvePoints;
        var quads = _curveQuads;

        // Phantom end knots offset beyond the end centres (_edgeBend, in this same pixel space):
        // pulling them apart vertically is what gives every edge its gentle bezier-like S while
        // the curve still lands exactly on both node centres.
        var startBend = new Vector2(0, -_edgeBend);
        var endBend = new Vector2(0, _edgeBend);

        // Sample the curve once, then emit one quad per segment from consecutive samples.
        for (var i = 0; i <= segments; i++)
            points[i] = NodeTreeCurves.Evaluate(path, i / (float)segments, startBend, endBend);

        // The stroke is `thickness` wide; the ribbon extends half a pixel beyond it on each side so
        // the shader's one-pixel coverage ramp can fade the edge out. UV.y carries the stroke's
        // half-width and UV.x the signed distance from the axis (the shader takes abs of it).
        var half = thickness * 0.5f;
        var extent = half + 0.5f;
        // The abstract DrawPrimitives overload ignores handle.Modulate, so apply it here; vertex
        // colors are linear (Color.FromSrgb), matching what the engine's own wrappers produce.
        var linear = Color.FromSrgb(color * handle.Modulate);
        var v = 0;
        for (var i = 0; i < segments; i++)
        {
            // Normal from the central difference of the neighbouring samples (one-sided at the
            // ends), falling back to a vertical normal if the samples coincide (zero-length edge).
            var tangent = points[i + 1] - points[Math.Max(i - 1, 0)];
            if (tangent.LengthSquared() < 1e-8f)
                tangent = new Vector2(0f, 1f);
            var normal = new Vector2(-tangent.Y, tangent.X) / tangent.Length() * extent;

            var a = points[i] + normal;
            var b = points[i] - normal;
            var c = points[i + 1] + normal;
            var d = points[i + 1] - normal;

            quads[v++] = new DrawVertexUV2DColor(a, new Vector2(extent, half), linear);
            quads[v++] = new DrawVertexUV2DColor(c, new Vector2(extent, half), linear);
            quads[v++] = new DrawVertexUV2DColor(d, new Vector2(-extent, half), linear);
            quads[v++] = new DrawVertexUV2DColor(a, new Vector2(extent, half), linear);
            quads[v++] = new DrawVertexUV2DColor(d, new Vector2(-extent, half), linear);
            quads[v++] = new DrawVertexUV2DColor(b, new Vector2(-extent, half), linear);
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, Texture.White, quads.AsSpan(0, segments * 6));
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        _dragging = true;
        args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function == EngineKeyFunctions.UIClick)
            _dragging = false;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);

        if (!_dragging)
            return;

        _pan += args.Relative;
        InvalidateArrange();
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);

        var zoom = Math.Clamp(_zoom + MathF.Sign(args.Delta.Y) * ZoomStep, MinZoom, MaxZoom);
        args.Handle();

        if (MathHelper.CloseTo(zoom, _zoom))
            return;

        var cursor = args.RelativePosition - Size / 2;
        _pan = cursor - (cursor - _pan) * (zoom / _zoom);
        _zoom = zoom;
        InvalidateMeasure();
        InvalidateArrange();
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();

        _dragging = false;
    }

    private readonly record struct Placement(Vector2 Position, bool Scaled, bool Auto);
}

public sealed class NodeTreeEdge(Control from, Control to)
{
    public readonly Control From = from;
    public readonly Control To = to;
    public Color Color;

    /// <summary>
    /// Orthogonal route in grid units (the same space as node positions), computed by
    /// <see cref="NodeTreeView.AutoLayout"/> and kept as reference data for analysis tooling.
    /// The view no longer draws it: every edge is rendered as a Catmull-Rom spline through
    /// <see cref="SplinePoints"/> (see <see cref="NodeTreeCurves"/>).
    /// </summary>
    public IReadOnlyList<Vector2>? Waypoints;

    /// <summary>
    /// Spline route in grid units: the two node centres followed by the dummy nodes the edge was
    /// expanded through, computed by <see cref="NodeTreeView.AutoLayout"/>. The view draws every
    /// edge as one Catmull-Rom spline through these points; null (or fewer than two points) when
    /// the edge has no dummy chain — same-rank edges, back edges, or edges touching a decoration —
    /// in which case the view falls back to the plain straight line between the node centres.
    /// </summary>
    public IReadOnlyList<Vector2>? SplinePoints;
}