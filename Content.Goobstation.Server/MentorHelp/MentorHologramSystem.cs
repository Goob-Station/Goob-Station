using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Shared.MentorHelp;
using Content.Goobstation.Shared.PAI;
using Content.Server._EinsteinEngines.Language;
using Content.Server.Actions;
using Content.Server.Administration.Logs;
using Content.Server.Mind;
using Content.Shared._EinsteinEngines.Language.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Eye;
using Content.Shared.GameTicking;
using Content.Shared.Ghost;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.MentorHelp;

public sealed partial class MentorHologramSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetConfigurationManager _netConfig = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private MentorHelpSystem _mentorHelp = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private VisibilitySystem _visibility = default!;

    private static readonly EntProtoId HologramPrototype = "MentorHologram";
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(0.25);

    private readonly Dictionary<NetUserId, EntityUid> _projections = new();

    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();
        InitializeVisibility();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        ShutdownVisibility();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        foreach (var (mentor, uid) in _projections.ToArray())
        {
            if (!TryComp<MentorProjectionComponent>(uid, out var projection)
                || !TryComp<MentorHologramComponent>(uid, out var hologram))
            {
                _projections.Remove(mentor);
                continue;
            }

            if (projection.Body is { } body && TerminatingOrDeleted(body))
            {
                EndProjection(mentor, "mentor-hologram-return-body");
                continue;
            }

            if (!TryGetTarget(projection.Player, out var target))
            {
                EndProjection(mentor, "mentor-hologram-return-player-gone");
                continue;
            }

            if (projection.Target != target)
                SetTarget((uid, projection), target.Value);

            UpdateLeash((uid, hologram), target.Value);
            UpdateChassis((uid, hologram), projection);
        }
    }

    public bool IsProjecting(MentorTicket ticket)
    {
        return TryGetHologram(ticket, out _);
    }

    public bool TryGetHologram(MentorTicket ticket, out EntityUid hologram)
    {
        hologram = default;
        return ticket.Mentor is { } mentor
               && _projections.TryGetValue(mentor, out hologram)
               && TryComp<MentorProjectionComponent>(hologram, out var projection)
               && projection.Ticket == ticket.Id;
    }

    public bool TryGetTicket(NetUserId mentor, out int ticket)
    {
        ticket = default;
        if (!_projections.TryGetValue(mentor, out var hologram)
            || !TryComp<MentorProjectionComponent>(hologram, out var projection))
            return false;

        ticket = projection.Ticket;
        return true;
    }

    public bool TryProject(ICommonSession mentor, MentorTicket ticket, [NotNullWhen(false)] out string? reason)
    {
        reason = null;

        if (_projections.ContainsKey(mentor.UserId))
        {
            reason = "mentor-hologram-fail-already";
            return false;
        }

        if (!TryGetTarget(ticket.Player, out var target)
            || !_player.TryGetSessionById(ticket.Player, out var player))
        {
            reason = "mentor-hologram-fail-player";
            return false;
        }

        if (mentor.AttachedEntity is not { } current
            || !_mind.TryGetMind(mentor, out var mindId, out var mind))
        {
            reason = "mentor-hologram-fail-lobby";
            return false;
        }

        var ghost = CompOrNull<GhostComponent>(current);
        if (mind.CurrentEntity != current || mind.IsVisitingEntity && ghost == null)
        {
            reason = "mentor-hologram-fail-visiting";
            return false;
        }

        var origin = _transform.GetMapCoordinates(current);
        var originName = ToPrettyString(current);
        var returnMode = GetReturnMode(current, ghost);

        var uid = Spawn(HologramPrototype, _transform.GetMoverCoordinates(target.Value));
        _metaData.SetEntityName(uid, mentor.Name);
        _visibility.SetLayer(uid, (ushort) VisibilityFlags.MentorHologram);

        var hologram = Comp<MentorHologramComponent>(uid);
        hologram.ProjectedAt = _timing.CurTime;
        hologram.Chassis = GetChassis(mentor, hologram.Chassis);
        Dirty(uid, hologram);

        var projection = AddComp<MentorProjectionComponent>(uid);
        projection.Ticket = ticket.Id;
        projection.Mentor = mentor.UserId;
        projection.Player = ticket.Player;
        projection.Mind = mindId;
        projection.ReturnMode = returnMode;
        projection.GhostVisiting = mind.IsVisitingEntity;
        projection.GhostCanReturn = ghost?.CanReturnToBody ?? false;
        projection.GhostTimeOfDeath = ghost?.TimeOfDeath;
        _projections[mentor.UserId] = uid;

        _pvs.AddForceSend(uid, player);
        SetTarget((uid, projection), target.Value);

        foreach (var action in hologram.Actions)
        {
            if (_actions.AddAction(uid, action) is { } actionUid)
                _pvs.AddForceSend(actionUid, mentor);
        }

        if (ghost == null && !_mobState.IsDead(current))
        {
            EnsureComp<MentorBodyComponent>(current).Mentor = mentor.UserId;
            projection.Body = current;
        }

        if (projection.GhostVisiting)
            _mind.UnVisit(mindId, mind);

        if (mind.OwnedEntity is { } owned && !HasComp<GhostComponent>(owned))
            _mind.Visit(mindId, uid, mind);
        else
            _mind.TransferTo(mindId, uid, mind: mind);

        _adminLog.Add(LogType.MentorHelp, LogImpact.Medium,
            $"{mentor:mentor} projected to {player:player} for mentor ticket {ticket.Id}, from {originName:body} at {origin:origin} to {_transform.GetMapCoordinates(uid):destination}, as {hologram.Chassis.Id:chassis}");

        _mentorHelp.RefreshTicket(ticket.Id);
        return true;
    }

    public void EndProjection(NetUserId mentor, string reason)
    {
        if (_projections.TryGetValue(mentor, out var uid)
            && TryComp<MentorProjectionComponent>(uid, out var projection))
            End((uid, projection), reason, true);
    }

    private void End(Entity<MentorProjectionComponent> ent, string reason, bool restore)
    {
        if (!_projections.Remove(ent.Comp.Mentor))
            return;

        var coordinates = Transform(ent).Coordinates;
        var position = _transform.GetMapCoordinates(ent.Owner);

        ClearHighlight(ent);

        if (ent.Comp.Body is { } body)
            RemCompDeferred<MentorBodyComponent>(body);

        if (_player.TryGetSessionById(ent.Comp.Player, out var player))
            _pvs.RemoveForceSend(ent, player);

        if (restore)
            RestoreMind(ent, coordinates);

        if (_player.TryGetSessionById(ent.Comp.Mentor, out var mentor) && restore)
            _popup.PopupCursor(Loc.GetString(reason), mentor);

        _adminLog.Add(LogType.MentorHelp, LogImpact.Low,
            $"{mentor:mentor} stopped projecting to {player:player} for mentor ticket {ent.Comp.Ticket} at {position:position}: {reason}");

        if (!TerminatingOrDeleted(ent))
            QueueDel(ent);

        _mentorHelp.RefreshTicket(ent.Comp.Ticket);
    }

    private bool TryGetTarget(NetUserId user, [NotNullWhen(true)] out EntityUid? target)
    {
        target = null;
        if (!_player.TryGetSessionById(user, out var session)
            || session.AttachedEntity is not { } attached
            || TerminatingOrDeleted(attached)
            || Transform(attached).MapID == MapId.Nullspace)
            return false;

        target = attached;
        return true;
    }

    private void SetTarget(Entity<MentorProjectionComponent> ent, EntityUid target)
    {
        ent.Comp.Target = target;

        if (TryComp<LanguageKnowledgeComponent>(target, out var knowledge))
            EntityManager.CopyComponent(target, ent.Owner, knowledge);

        if (TryComp<UniversalLanguageSpeakerComponent>(target, out var universal))
            EntityManager.CopyComponent(target, ent.Owner, universal);
        else
            RemComp<UniversalLanguageSpeakerComponent>(ent);

        _language.UpdateEntityLanguages(ent.Owner);
    }

    private void UpdateLeash(Entity<MentorHologramComponent> ent, EntityUid target)
    {
        var position = _transform.GetMapCoordinates(ent.Owner);
        if (_transform.GetMapCoordinates(target).InRange(position, ent.Comp.LeashRange))
            return;

        _transform.SetCoordinates(ent, _transform.GetMoverCoordinates(target));
        _transform.AttachToGridOrMap(ent);
        ent.Comp.ProjectedAt = _timing.CurTime;
        Dirty(ent);
    }

    private void UpdateChassis(Entity<MentorHologramComponent> ent, MentorProjectionComponent projection)
    {
        if (!_player.TryGetSessionById(projection.Mentor, out var mentor))
            return;

        var chassis = GetChassis(mentor, ent.Comp.Chassis);
        if (chassis == ent.Comp.Chassis)
            return;

        ent.Comp.Chassis = chassis;
        ent.Comp.ProjectedAt = _timing.CurTime;
        Dirty(ent);

        _adminLog.Add(LogType.MentorHelp, LogImpact.Low,
            $"{mentor:mentor} changed their hologram to {chassis.Id:chassis} in mentor ticket {projection.Ticket}");
    }

    private ProtoId<PaiChassisPrototype> GetChassis(ICommonSession mentor, ProtoId<PaiChassisPrototype> fallback)
    {
        var chassis = new ProtoId<PaiChassisPrototype>(_netConfig.GetClientCVar(mentor.Channel, GoobCVars.MentorHologramChassis));
        return _prototype.HasIndex(chassis) ? chassis : fallback;
    }

    [SubscribeLocalEvent]
    private void OnBodyDamaged(Entity<MentorBodyComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageIncreased)
            EndProjection(ent.Comp.Mentor, "mentor-hologram-return-body");
    }

    [SubscribeLocalEvent]
    private void OnBodyStateChanged(Entity<MentorBodyComponent> ent, ref MobStateChangedEvent args)
    {
        EndProjection(ent.Comp.Mentor, "mentor-hologram-return-body");
    }

    [SubscribeLocalEvent]
    private void OnDetached(Entity<MentorProjectionComponent> ent, ref PlayerDetachedEvent args)
    {
        End(ent, "mentor-hologram-return-detached", false);
    }

    [SubscribeLocalEvent]
    private void OnTerminating(Entity<MentorProjectionComponent> ent, ref EntityTerminatingEvent args)
    {
        End(ent, "mentor-hologram-return-detached", false);
    }

    [SubscribeLocalEvent]
    private void OnReturnAction(Entity<MentorProjectionComponent> ent, ref MentorReturnActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        EndProjection(ent.Comp.Mentor, "mentor-hologram-return-manual");
    }

    [SubscribeLocalEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        var tickets = new List<int>();
        foreach (var uid in _projections.Values)
        {
            if (TryComp<MentorProjectionComponent>(uid, out var projection))
                tickets.Add(projection.Ticket);
        }

        _projections.Clear();

        foreach (var ticket in tickets)
        {
            _mentorHelp.RefreshTicket(ticket);
        }
    }
}
