using Content.Shared.Hands.Components;

namespace Content.Shared.Hands.EntitySystems;

public abstract partial class SharedHandsSystem
{
    public bool IsHandUsable(Entity<HandsComponent?> ent, string handId)
    {
        return IsHandUsable(ent, handId, out _);
    }

    public bool IsHandUsable(Entity<HandsComponent?> ent, string handId, out LocId? reason)
    {
        reason = null;
        if (!TryGetHand(ent, handId, out var hand))
            return false;

        var ev = new HandUsableEvent(handId, hand.Value.Location);
        RaiseLocalEvent(ent.Owner, ref ev);
        reason = ev.Reason;
        return ev.Usable;
    }
}

[ByRefEvent]
public record struct HandUsableEvent(string HandId, HandLocation Location, bool Usable = true, LocId? Reason = null);
