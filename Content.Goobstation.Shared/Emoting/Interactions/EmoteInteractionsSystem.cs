using Content.Goobstation.Common.Emoting;
using Content.Shared.ActionBlocker;
using Content.Shared.Ghost;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Emoting.Interactions;

public sealed partial class EmoteInteractionsSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;

    public List<EmoteInteraction> GetInteractions(EntityUid user, EntityUid target)
    {
        if (TerminatingOrDeleted(user) || TerminatingOrDeleted(target) || HasComp<GhostComponent>(user))
            return new List<EmoteInteraction>();

        _interaction.TryGetUsedEntity(user, out var used);
        var ev = new GetEmoteInteractionsEvent(user,
            target,
            used,
            HasComp<HandsComponent>(user),
            _actionBlocker.CanInteract(user, target),
            _interaction.InRangeAndAccessible(user, target));
        RaiseLocalEvent(target, ev, true);

        ev.Interactions.Sort(static (a, b) => a.Priority != b.Priority
            ? b.Priority.CompareTo(a.Priority)
            : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
        return ev.Interactions;
    }

    public void RequestInteraction(EntityUid target, string id)
    {
        RaisePredictiveEvent(new RequestEmoteInteractionEvent(GetNetEntity(target), id));
    }

    [EventSubscription]
    private void OnRequest(RequestEmoteInteractionEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user
            || !TryGetEntity(msg.Target, out var target))
            return;

        foreach (var interaction in GetInteractions(user, target.Value))
        {
            if (interaction.Id != msg.Id)
                continue;

            if (!interaction.Disabled)
                interaction.Act?.Invoke();
            return;
        }
    }
}

[Serializable, NetSerializable]
public sealed class RequestEmoteInteractionEvent(NetEntity target, string id) : EntityEventArgs
{
    public readonly NetEntity Target = target;
    public readonly string Id = id;
}
