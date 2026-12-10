using Content.Server.Wires;
using Content.Shared.Silicons.StationAi;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.Player;

namespace Content.Goobstation.Server.Silicon;

/// <summary>
/// Gives the station AI remote access to powered UIs and wire panels.
/// </summary>
public sealed partial class AiRemoteAccessSystem : EntitySystem
{
    [Dependency] private WiresSystem _wires = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<ActivatableUIComponent> ent, ref MapInitEvent args)
    {
        _wires.EnsureAiWhitelist(ent);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<WiresComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess
            || !args.CanInteract
            || !HasComp<StationAiHeldComponent>(args.User)
            || !TryComp<StationAiWhitelistComponent>(ent, out var whitelist)
            || !whitelist.Enabled
            || !TryComp<ActorComponent>(args.User, out var actor))
            return;

        var uid = ent.Owner;
        var session = actor.PlayerSession;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("station-ai-digital-wires-verb"),
            Act = () => _wires.OpenUserInterface(uid, session),
        });
    }
}
