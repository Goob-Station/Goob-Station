using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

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

    // Reusable vertex buffer for DrawThickLine: stackalloc (localloc) does not pass the
    // content sandbox's IL verification, so a per-control buffer is used instead.
    private readonly Vector2[] _thickLineQuad = new Vector2[6];
    private bool _dragging;

    public NodeTreeView()
    {
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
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
            _edges[i].Waypoints = edgeGraphIndex[i] >= 0 ? result.EdgeWaypoints[edgeGraphIndex[i]] : null;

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
        // Draw works in physical pixels (PixelCenter is physical), while _pan and Size are virtual.
        var origin = (Size / 2 + _pan) * UIScale;

        // Two passes: regular edges first, highlighted chains last, so no other line can draw over
        // the highlight.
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

                // Draw the layout's own polyline — parent, routing waypoints, child — as straight
                // segments. The elbow bends and lane offsets the renderer used to layer on top only
                // ever added crossings the graph itself doesn't have.
                var color = prereq
                    ? PrerequisiteHighlightColor
                    : dependent ? DependentHighlightColor : edge.Color;
                var width = highlighted ? highlightThickness : thickness;
                var previous = PixelCenter(edge.From);
                if (edge.Waypoints is { Count: > 0 })
                {
                    // Every cross-rank edge bends through the layout's orthogonal channel route
                    // instead of cutting across whole ranks.
                    foreach (var waypoint in edge.Waypoints)
                    {
                        var next = origin + waypoint * Spacing * _zoom * UIScale;
                        DrawThickLine(handle, previous, next, width, color);
                        previous = next;
                    }
                }

                DrawThickLine(handle, previous, PixelCenter(edge.To), width, color);
            }
        }
    }

    private static Vector2 PixelCenter(Control control)
    {
        return (Vector2) control.PixelPosition + (Vector2) control.PixelSize / 2;
    }

    /// <summary>
    /// Draws one edge segment as a screen-space quad oriented along the segment. An axis-aligned
    /// bounding rect only works for the orthogonal runs of elbow routing; the straight segments
    /// through the layout's waypoints are diagonal, and their bounding box would smear across
    /// everything the segment spans.
    /// </summary>
    private void DrawThickLine(DrawingHandleScreen handle, Vector2 from, Vector2 to, float thickness, Color color)
    {
        var direction = to - from;
        var length = direction.Length();
        if (length < 0.0001f)
            return;

        // Extend the quad by half the line width past both endpoints. Consecutive segments meet at
        // waypoints, and without the overlap every 90° elbow leaves a sub-pixel notch on its outer
        // corner that shimmers while the view is panned or zoomed. The extension is collinear with
        // the segment, so straight runs are unaffected, and at the edge endpoints it tucks under
        // the node icons drawn on top.
        var unit = direction / length;
        var start = from - unit * (thickness * 0.5f);
        var end = to + unit * (thickness * 0.5f);

        // Perpendicular offset of half the line width at both ends of the segment.
        var normal = new Vector2(-unit.Y, unit.X) * (thickness * 0.5f);
        var quad = _thickLineQuad;
        quad[0] = start + normal;
        quad[1] = end + normal;
        quad[2] = end - normal;
        quad[3] = start + normal;
        quad[4] = end - normal;
        quad[5] = start - normal;

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, quad, color);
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
    /// <see cref="NodeTreeView.AutoLayout"/>. Null or empty means the edge is drawn as a plain
    /// straight line between the two node centers.
    /// </summary>
    public IReadOnlyList<Vector2>? Waypoints;
}