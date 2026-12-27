using System.Numerics;

namespace Content.Client.Clickable;

public sealed partial class ClickableSystem
{
    private bool CheckHitTest(EntityUid uid, Vector2 worldPos)
    {
        var ev = new ClickHitTestEvent(worldPos);
        RaiseLocalEvent(uid, ref ev);
        return ev.Hit;
    }
}

[ByRefEvent]
public record struct ClickHitTestEvent(Vector2 WorldPosition, bool Hit = false);
