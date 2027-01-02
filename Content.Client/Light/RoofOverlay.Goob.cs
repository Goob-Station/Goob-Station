using System.Runtime.InteropServices;
using Robust.Client.Graphics;

namespace Content.Client.Light;

public sealed partial class RoofOverlay
{
    private readonly List<WorldRect> _rects = new();

    private bool AnyGridHas<T>() where T : IComponent
    {
        foreach (var grid in _grids)
        {
            if (_entManager.HasComponent<T>(grid.Owner))
                return true;
        }

        return false;
    }

    private void FlushRects(DrawingHandleWorld handle)
    {
        handle.DrawRectsUnmodulated(CollectionsMarshal.AsSpan(_rects));
        _rects.Clear();
    }
}
