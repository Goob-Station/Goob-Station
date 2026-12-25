using Robust.Shared.Utility;

namespace Content.Goobstation.Common.Emoting;

public sealed class EmoteInteraction
{
    public string Id = string.Empty;
    public string Name = string.Empty;
    public string? Description;
    public SpriteSpecifier? Icon;
    public EntityUid? IconEntity;
    public string? Group;
    public SpriteSpecifier? GroupIcon;
    public string? ParentGroup;
    public SpriteSpecifier? ParentGroupIcon;
    public int Priority;
    public bool Disabled;
    public Action? Act;
}

public sealed class GetEmoteInteractionsEvent(
    EntityUid user,
    EntityUid target,
    EntityUid? used,
    bool hasHands,
    bool canInteract,
    bool canAccess) : EntityEventArgs
{
    public readonly EntityUid User = user;
    public readonly EntityUid Target = target;
    public readonly EntityUid? Used = used;
    public readonly bool HasHands = hasHands;
    public readonly bool CanInteract = canInteract;
    public readonly bool CanAccess = canAccess;
    public readonly List<EmoteInteraction> Interactions = new();

    public bool Contains(string id)
    {
        foreach (var interaction in Interactions)
        {
            if (interaction.Id == id)
                return true;
        }

        return false;
    }
}
