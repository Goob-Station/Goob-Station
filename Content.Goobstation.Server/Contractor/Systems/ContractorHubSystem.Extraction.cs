// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using Content.Goobstation.Common.Contractor;
using Content.Goobstation.Common.Effects;
using Content.Goobstation.Server.Contractor.Components;
using Content.Goobstation.Shared.Contractor;
using Content.Server.Antag;
using Content.Server.DoAfter;
using Content.Server.Hands.Systems;
using Content.Server.Shuttles.Systems;
using Content.Server.Stack;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Maps;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using JetBrains.Annotations;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Goobstation.Server.Contractor.Systems;

public sealed partial class ContractorHubSystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private ContractorJailSystem _jail = default!;
    [Dependency] private ContractorNewsSystem _news = default!;
    [Dependency] private DoAfterSystem _doAfter = default!;
    [Dependency] private EmergencyShuttleSystem _emergencyShuttle = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SparksSystem _sparks = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly LocId PortalLostMessage = "contractor-extraction-message-portal-lost";

    private static readonly ProtoId<StackPrototype> TelecrystalStack = "Telecrystal";

    private void InitializeExtraction()
    {
        SubscribeLocalEvent<ContractorHubComponent, ContractorExtractionDoAfterEvent>(OnExtractionDoAfter);
        SubscribeLocalEvent<ContractorHubComponent, ComponentShutdown>(OnHubShutdown);
    }

    private void OnExtractionDoAfter(Entity<ContractorHubComponent> ent, ref ContractorExtractionDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        // Everything could have changed while the signal was being sent.
        if (!CanCallExtraction(ent, args.User, out var contract, out var reason))
        {
            DenyExtraction(ent, args.User, reason.Value);
            return;
        }

        LightFlare(ent, contract, args.User);
    }

    private void OnHubShutdown(Entity<ContractorHubComponent> ent, ref ComponentShutdown args)
    {
        StopExtraction(ent);
    }

    /// <summary>
    /// Starts sending the extraction signal. The contractor and the target have to be in the extraction zone.
    /// </summary>
    /// <returns>False if the extraction cannot be called right now. The user is told why.</returns>
    [PublicAPI]
    public bool TryCallExtraction(Entity<ContractorHubComponent?> ent, EntityUid user)
    {
        if (!Resolve(ent, ref ent.Comp))
            return false;

        var hub = new Entity<ContractorHubComponent>(ent, ent.Comp);
        if (!CanCallExtraction(hub, user, out _, out var reason))
        {
            DenyExtraction(hub, user, reason.Value);
            return false;
        }

        var doAfter = new DoAfterArgs(EntityManager,
            user,
            hub.Comp.ExtractionCallDelay,
            new ContractorExtractionDoAfterEvent(),
            hub.Owner,
            used: hub.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            // The uplink can be in the inactive hand, holding it is checked at the end.
            BreakOnHandChange = false,
            CancelDuplicate = false,
            MultiplyDelay = false,
            Hidden = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return false;

        _popup.PopupEntity(Loc.GetString("contractor-extraction-popup-calling"), user, user);
        return true;
    }

    /// <summary>
    /// Removes the flare or the portal of the current extraction, so that a new one can be called.
    /// </summary>
    private void StopExtraction(Entity<ContractorHubComponent> ent)
    {
        if (ent.Comp.Extraction is not { } extraction)
            return;

        ent.Comp.Extraction = null;
        QueueDel(extraction);
    }

    /// <summary>
    /// Ends the current extraction if its time is up, the station is being evacuated,
    /// or something destroyed the portal, for example together with its grid.
    /// </summary>
    /// <returns>Whether the extraction was ended.</returns>
    private bool CheckExtraction(Entity<ContractorHubComponent> ent)
    {
        if (ent.Comp.Extraction is not { } extraction)
            return false;

        LocId message;
        if (TerminatingOrDeleted(extraction))
            message = PortalLostMessage;
        else if (_timing.CurTime >= ent.Comp.ExtractionEndTime)
            message = "contractor-extraction-message-expired";
        else if (IsEvacuating())
            message = "contractor-extraction-message-evacuation";
        else
            return false;

        StopExtraction(ent);
        NotifyOwner(ent, Loc.GetString(message), ent.Comp.DenySound);
        UpdateUi(ent);
        return true;
    }

    private bool IsEvacuating()
    {
        return _emergencyShuttle.EmergencyShuttleArrived || _emergencyShuttle.ShuttlesLeft;
    }

    private bool CanCallExtraction(
        Entity<ContractorHubComponent> ent,
        EntityUid user,
        [NotNullWhen(true)] out ContractorContract? contract,
        [NotNullWhen(false)] out LocId? reason)
    {
        reason = null;

        if (!TryGetActiveContract(ent.AsNullable(), out contract))
            reason = "contractor-extraction-popup-no-contract";
        else if (!_hands.IsHolding(user, ent.Owner))
            reason = "contractor-extraction-popup-not-held";
        else if (ent.Comp.Extraction != null)
            reason = "contractor-extraction-popup-in-progress";
        else if (IsEvacuating())
            reason = "contractor-extraction-popup-evacuation";
        // A target that is already in the jail of someone else is not in the zone either.
        else if (GetTargetBody(contract) is not { } target
                 || !IsInExtractionZone(ent.AsNullable(), user)
                 || !IsInExtractionZone(ent.AsNullable(), target))
            reason = "contractor-extraction-popup-not-in-zone";
        else if (!_turf.TryGetTileRef(_transform.GetMoverCoordinates(user), out var tile) || _turf.IsSpace(tile.Value))
            reason = "contractor-extraction-popup-no-floor";

        return reason == null;
    }

    private void DenyExtraction(Entity<ContractorHubComponent> ent, EntityUid user, LocId reason)
    {
        _popup.PopupEntity(Loc.GetString(reason), user, user, PopupType.MediumCaution);
        _audio.PlayEntity(ent.Comp.DenySound, user, ent);
    }

    private void LightFlare(Entity<ContractorHubComponent> ent, ContractorContract contract, EntityUid user)
    {
        // Relative to the grid even if the contractor sits on something.
        var flare = SpawnAtPosition(ent.Comp.Flare, _transform.GetMoverCoordinates(user));
        var flareComp = Comp<ContractorFlareComponent>(flare);
        flareComp.Hub = ent;
        flareComp.OpenTime = _timing.CurTime + flareComp.OpenDelay;

        ent.Comp.Extraction = flare;
        ent.Comp.ExtractionEndTime = _timing.CurTime + ent.Comp.ExtractionDuration;

        _popup.PopupEntity(Loc.GetString("contractor-extraction-popup-flare-lit"), user, user);
        _adminLog.Add(LogType.Action,
            LogImpact.Medium,
            $"{ToPrettyString(user):player} called for an extraction of {ToPrettyString(contract.TargetBody):target}");
        UpdateUi(ent);
    }

    /// <summary>
    /// Opens portals at the flares that burned long enough.
    /// </summary>
    private void UpdateFlares()
    {
        var query = EntityQueryEnumerator<ContractorFlareComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var flare, out var xform))
        {
            if (_timing.CurTime < flare.OpenTime || flare.Hub is not { } hub)
                continue;

            if (!TryComp<ContractorHubComponent>(hub, out var hubComp) || hubComp.Extraction != uid)
            {
                QueueDel(uid);
                continue;
            }

            // The hub may be paused and not update on its own.
            if (!CheckExtraction((hub, hubComp)))
                OpenPortal((hub, hubComp), (uid, flare), xform.Coordinates);
        }
    }

    private void OpenPortal(
        Entity<ContractorHubComponent> ent,
        Entity<ContractorFlareComponent> flare,
        EntityCoordinates coordinates)
    {
        var portal = SpawnAtPosition(flare.Comp.Portal, coordinates);
        Comp<ContractorPortalComponent>(portal).Hub = ent;

        ent.Comp.Extraction = portal;
        QueueDel(flare);

        _sparks.DoSparks(coordinates, 4, 4);
        NotifyOwner(ent, Loc.GetString("contractor-extraction-message-portal-opened"), ent.Comp.ConfirmSound);
        UpdateUi(ent);
    }

    /// <summary>
    /// Takes the targets that reached their portals.
    /// </summary>
    private void UpdatePortals()
    {
        var query = EntityQueryEnumerator<ContractorPortalComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var portal, out var xform))
        {
            if (!TryComp<ContractorHubComponent>(portal.Hub, out var hub)
                || hub.Extraction != uid
                || !TryGetActiveContract((portal.Hub.Value, hub), out var contract))
            {
                QueueDel(uid);
                continue;
            }

            // The hub may be paused and not update on its own.
            if (CheckExtraction((portal.Hub.Value, hub)))
                continue;

            if (GetTargetBody(contract) is { } target
                && _transform.InRange(Transform(target).Coordinates, xform.Coordinates, portal.Range))
                ExtractTarget((portal.Hub.Value, hub), (uid, portal), contract, target);
        }
    }

    private void ExtractTarget(
        Entity<ContractorHubComponent> ent,
        Entity<ContractorPortalComponent> portal,
        ContractorContract contract,
        EntityUid target)
    {
        if (contract.ChosenDifficulty is not { } difficulty)
            return;

        // The jail heals and moves the target, so remember how they were delivered.
        var dead = _mobState.IsDead(target);
        var coordinates = Transform(portal).Coordinates;

        // The portal is used up no matter what happens next.
        StopExtraction(ent);

        if (!_jail.TryImprison(target,
                portal.Comp.Jail,
                coordinates,
                contract.Zones[difficulty].Coordinates,
                ent.Comp.ExtractionRange,
                ent.Comp.Station))
        {
            NotifyOwner(ent, Loc.GetString(PortalLostMessage), ent.Comp.DenySound);
            UpdateUi(ent);
            return;
        }

        if (TryComp<ContractorPrisonerComponent>(target, out var prisoner))
            _news.PrepareStory(prisoner.Jail, ent, ent.Comp.Station, contract);

        var earned = ent.Comp.UnclaimedTelecrystals;
        TryCompleteContract(ent.AsNullable(), dead);
        earned = ent.Comp.UnclaimedTelecrystals - earned;

        _adminLog.Add(LogType.Teleport,
            LogImpact.High,
            $"{ToPrettyString(GetOwnerBody(ent)):player} extracted {ToPrettyString(target):target} ({(dead ? "dead" : "alive")}) from {coordinates} and earned {earned} telecrystals");
        NotifyOwner(ent,
            Loc.GetString(dead ? "contractor-extraction-message-completed-dead" : "contractor-extraction-message-completed",
                ("target", FormattedMessage.EscapeText(contract.TargetName)),
                ("reward", earned)),
            ent.Comp.ConfirmSound);
    }

    /// <summary>
    /// Gives the earned telecrystals to the user.
    /// </summary>
    private void ClaimTelecrystals(Entity<ContractorHubComponent> ent, EntityUid user)
    {
        var amount = ent.Comp.UnclaimedTelecrystals;
        if (amount <= 0)
            return;

        // Reset first, so that the same telecrystals cannot be claimed twice.
        ent.Comp.UnclaimedTelecrystals = 0;

        var stack = _stack.SpawnAtPosition(amount, TelecrystalStack, Transform(user).Coordinates);
        _hands.PickupOrDrop(user, stack);
        _audio.PlayEntity(ent.Comp.ClaimSound, user, ent);
        _adminLog.Add(LogType.Action,
            LogImpact.Low,
            $"{ToPrettyString(user):player} claimed {amount} telecrystals for completed contracts");
        UpdateUi(ent);
    }

    /// <summary>
    /// Sends a private message from the handlers to the contractor, wherever they are.
    /// </summary>
    /// <param name="ent">The hub.</param>
    /// <param name="message">Markup text, names in it have to be escaped.</param>
    /// <param name="sound">Sound that only the contractor hears.</param>
    private void NotifyOwner(Entity<ContractorHubComponent> ent, string message, SoundSpecifier sound)
    {
        if (GetOwnerBody(ent) is { } body)
            _antag.SendBriefing(body, message, Color.Crimson, sound);
    }
}
