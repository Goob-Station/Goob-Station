using System.Linq;
using Content.Goobstation.Common.Emoting;
using Content.Shared.InteractionVerbs.Events;
using Robust.Shared.Prototypes;

namespace Content.Shared.InteractionVerbs;

public abstract partial class SharedInteractionVerbsSystem
{
    private const string EmoteInteractionPrefix = "interaction-verb:";
    private const string UnreachableLocale = "interaction-verb-cannot-reach";

    private void OnGetTargetEmoteInteractions(Entity<InteractionVerbsComponent> entity, ref GetEmoteInteractionsEvent args)
    {
        AddEmoteInteractions(entity.Comp.AllowedVerbs.Select(_protoMan.Index), args);
    }

    private void OnGetEmoteInteractions(GetEmoteInteractionsEvent args)
    {
        if (!TryComp<OwnInteractionVerbsComponent>(args.User, out var own))
            return;

        var verbs = new List<ProtoId<InteractionVerbPrototype>>(own.AllowedVerbs);
        var getVerbsEv = new GetInteractionVerbsEvent(verbs);
        RaiseLocalEvent(args.User, ref getVerbsEv);

        AddEmoteInteractions(verbs.Select(_protoMan.Index).Union(_globalPrototypes), args);
    }

    private void AddEmoteInteractions(IEnumerable<InteractionVerbPrototype> verbs, GetEmoteInteractionsEvent args)
    {
        if (!TryComp<OwnInteractionVerbsComponent>(args.User, out var own))
            return;

        foreach (var proto in verbs)
        {
            var id = EmoteInteractionPrefix + proto.ID;
            if (args.Contains(id))
                continue;

            var verbArgs = new InteractionArgs(args.User, args.Target, args.Used, args.CanAccess, args.CanInteract, args.HasHands, null);
            var isEnabled = PerformChecks(proto, ref verbArgs, out var skipAdding, out var errorLocale);
            if (skipAdding || errorLocale == UnreachableLocale)
                continue;

            var description = proto.Description;
            if (!isEnabled)
                description = Loc.GetString(errorLocale!);
            else if (!CheckVerbCooldown(proto, verbArgs, out var remainingTime, own))
            {
                isEnabled = false;
                description = Loc.GetString("interaction-verb-cooldown", ("seconds", remainingTime.TotalSeconds));
            }

            args.Interactions.Add(new EmoteInteraction
            {
                Id = id,
                Name = proto.Name,
                Description = description,
                Icon = proto.Icon,
                Priority = proto.Priority,
                Disabled = !isEnabled,
                Act = () =>
                {
                    if (StartVerb(proto, verbArgs) && proto.DoContactInteraction)
                        _interactions.DoContactInteraction(verbArgs.User, verbArgs.Target);
                },
            });
        }
    }
}
