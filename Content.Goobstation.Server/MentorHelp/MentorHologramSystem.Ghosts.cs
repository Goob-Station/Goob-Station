using Content.Server.Administration.Managers;
using Content.Server.GameTicking;
using Content.Server.Ghost;
using Content.Shared.Administration;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Goobstation.Server.MentorHelp;

public sealed partial class MentorHologramSystem
{
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private GhostSystem _ghost = default!;

    private MentorReturnMode GetReturnMode(EntityUid uid, GhostComponent? ghost)
    {
        if (ghost == null)
            return MentorReturnMode.Body;

        return Prototype(uid)?.ID == GameTicker.AdminObserverPrototypeName.Id
            ? MentorReturnMode.AdminGhost
            : MentorReturnMode.Ghost;
    }

    private void RestoreMind(Entity<MentorProjectionComponent> ent, EntityCoordinates coordinates)
    {
        var mindId = ent.Comp.Mind;
        if (!TryComp<MindComponent>(mindId, out var mind) || mind.CurrentEntity != ent.Owner)
            return;

        var hasBody = false;
        if (mind.VisitingEntity == ent.Owner)
        {
            hasBody = mind.OwnedEntity is { } owned && !TerminatingOrDeleted(owned);
            _mind.UnVisit(mindId, mind);
        }

        if (hasBody && ent.Comp.ReturnMode == MentorReturnMode.Body)
            return;

        var visiting = hasBody && ent.Comp.GhostVisiting;
        var canReturn = visiting && ent.Comp.GhostCanReturn;

        if (ent.Comp.ReturnMode == MentorReturnMode.AdminGhost
            && _player.TryGetSessionById(ent.Comp.Mentor, out var session)
            && _admin.HasAdminFlag(session, AdminFlags.Admin))
        {
            SpawnAdminGhost((mindId, mind), session, coordinates, visiting, canReturn);
            return;
        }

        if (_ghost.SpawnGhost((mindId, mind), coordinates, visiting) is not { } ghost)
            return;

        _ghost.SetCanReturnToBody((ghost, null), canReturn);

        if (ent.Comp.GhostTimeOfDeath is { } timeOfDeath)
            _ghost.SetTimeOfDeath((ghost, null), timeOfDeath);
    }

    private void SpawnAdminGhost(Entity<MindComponent> mind, ICommonSession session, EntityCoordinates coordinates, bool visiting, bool canReturn)
    {
        var ghost = Spawn(GameTicker.AdminObserverPrototypeName, coordinates);
        _transform.AttachToGridOrMap(ghost);

        var name = visiting && !string.IsNullOrWhiteSpace(mind.Comp.CharacterName)
            ? mind.Comp.CharacterName
            : session.Name;
        _metaData.SetEntityName(ghost, name);

        if (visiting)
            _mind.Visit(mind, ghost, mind.Comp);
        else
            _mind.TransferTo(mind, ghost, mind: mind.Comp);

        _ghost.SetCanReturnToBody((ghost, null), canReturn);
    }
}
