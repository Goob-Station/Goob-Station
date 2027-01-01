// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Server.Contractor.Components;
using Content.Goobstation.Shared.Contractor;
using Content.Shared.Database;
using Content.Shared.FixedPoint;
using Content.Shared.Popups;
using Content.Shared.Roles.Components;
using Content.Shared.Store.Components;
using Robust.Shared.Map;

namespace Content.Goobstation.Server.Contractor.Systems;

public sealed partial class ContractorHubSystem
{
    private void InitializeUi()
    {
        Subs.BuiEvents<ContractorHubComponent>(ContractorHubUiKey.Key,
            subs =>
            {
                subs.Event<ContractorHubRequestUpdateMessage>(OnRequestUpdate);
                subs.Event<ContractorHubAcceptMessage>(OnAccept);
                subs.Event<ContractorHubAbandonMessage>(OnAbandon);
                subs.Event<ContractorHubExtractMessage>(OnExtract);
                subs.Event<ContractorHubClaimMessage>(OnClaim);
            });
    }

    private void OnRequestUpdate(Entity<ContractorHubComponent> ent, ref ContractorHubRequestUpdateMessage args)
    {
        // A new hub belongs to the first traitor who logs in.
        if (_mind.TryGetMind(args.Actor, out var mind, out _)
            && _role.MindHasRole<TraitorRoleComponent>(mind))
            TrySetupHub(ent.AsNullable(), mind);

        if (IsOwner(ent, args.Actor))
            SendContracts(ent, args.Actor);
        else
            _ui.ServerSendUiMessage(ent.Owner, ContractorHubUiKey.Key, new ContractorHubUnavailableMessage(), args.Actor);
    }

    private void OnAccept(Entity<ContractorHubComponent> ent, ref ContractorHubAcceptMessage args)
    {
        if (!IsOwner(ent, args.Actor))
            return;

        if (TryAcceptContract(ent.AsNullable(), args.ContractId, args.Difficulty)
            && TryGetActiveContract(ent.AsNullable(), out var contract))
        {
            _adminLog.Add(LogType.Action,
                LogImpact.Medium,
                $"{ToPrettyString(args.Actor):player} accepted a contract to kidnap {ToPrettyString(contract.TargetBody):target} at {contract.Zones[args.Difficulty].Name}");
            return;
        }

        // The window was showing something outdated.
        SendContracts(ent, args.Actor);
    }

    private void OnAbandon(Entity<ContractorHubComponent> ent, ref ContractorHubAbandonMessage args)
    {
        if (!IsOwner(ent, args.Actor))
            return;

        if (TryGetActiveContract(ent.AsNullable(), out var contract)
            && contract.Id == args.ContractId
            && TryAbandonContract(ent.AsNullable()))
        {
            _adminLog.Add(LogType.Action,
                LogImpact.Low,
                $"{ToPrettyString(args.Actor):player} abandoned a contract to kidnap {ToPrettyString(contract.TargetBody):target}");
            return;
        }

        SendContracts(ent, args.Actor);
    }

    private void OnExtract(Entity<ContractorHubComponent> ent, ref ContractorHubExtractMessage args)
    {
        if (IsOwner(ent, args.Actor))
            TryCallExtraction(ent.AsNullable(), args.Actor);
    }

    private void OnClaim(Entity<ContractorHubComponent> ent, ref ContractorHubClaimMessage args)
    {
        if (IsOwner(ent, args.Actor))
            ClaimTelecrystals(ent, args.Actor);
    }

    /// <summary>
    /// Refreshes the window of the owner, if it is open.
    /// </summary>
    private void UpdateUi(Entity<ContractorHubComponent> ent)
    {
        foreach (var actor in _ui.GetActors(ent.Owner, ContractorHubUiKey.Key))
        {
            if (IsOwner(ent, actor))
                SendContracts(ent, actor);
        }
    }

    /// <summary>
    /// Tells the contractor that the target of the active contract is gone.
    /// </summary>
    private void NotifyTargetLost(Entity<ContractorHubComponent> ent, bool destroyed)
    {
        if (GetOwnerBody(ent) is { } body)
            _popup.PopupEntity(Loc.GetString(destroyed ? "contractor-hub-popup-target-destroyed" : "contractor-hub-popup-target-lost"), body, body, PopupType.LargeCaution);
    }

    private bool IsOwner(Entity<ContractorHubComponent> ent, EntityUid user)
    {
        return ent.Comp.OwnerMind is { } owner && _mind.TryGetMind(user, out var mind, out _) && mind == owner;
    }

    private void SendContracts(Entity<ContractorHubComponent> ent, EntityUid user)
    {
        _ui.ServerSendUiMessage(ent.Owner, ContractorHubUiKey.Key, GetUiMessage(ent), user);
    }

    private ContractorHubUpdateMessage GetUiMessage(Entity<ContractorHubComponent> ent)
    {
        var contracts = new List<ContractorContractInfo>(ent.Comp.Contracts.Count);
        foreach (var contract in ent.Comp.Contracts)
        {
            var zones = new List<ContractorZoneInfo>(contract.Zones.Count);
            foreach (var difficulty in GetDifficulties())
            {
                if (contract.Zones.TryGetValue(difficulty.ID, out var zone))
                    zones.Add(new ContractorZoneInfo(difficulty.ID, zone.Name, contract.Rewards[difficulty.ID]));
            }

            contracts.Add(new ContractorContractInfo(contract.Id,
                contract.Status,
                contract.TargetName,
                contract.TargetJob,
                contract.Reason,
                zones,
                contract.ChosenDifficulty,
                contract.TargetExtractedDead));
        }

        var reputation = FixedPoint2.Zero;
        if (TryComp<StoreComponent>(ent, out var store))
            reputation = store.Balance.GetValueOrDefault(ent.Comp.ReputationCurrency);

        return new ContractorHubUpdateMessage(contracts,
            ent.Comp.MaxContracts,
            ent.Comp.UnclaimedTelecrystals,
            reputation,
            GetExtractionInfo(ent));
    }

    private ContractorExtractionInfo? GetExtractionInfo(Entity<ContractorHubComponent> ent)
    {
        if (!TryGetActiveContract(ent.AsNullable(), out var contract)
            || contract.ChosenDifficulty is not { } difficulty)
            return null;

        var phase = ContractorExtractionPhase.None;
        var phaseEndTime = TimeSpan.Zero;

        if (TryComp<ContractorFlareComponent>(ent.Comp.Extraction, out var flare))
        {
            phase = ContractorExtractionPhase.Flare;
            phaseEndTime = flare.OpenTime;
        }
        else if (ent.Comp.Extraction != null)
        {
            phase = ContractorExtractionPhase.Portal;
            phaseEndTime = ent.Comp.ExtractionEndTime;
        }

        // The grid with the zone could have been destroyed.
        var zone = contract.Zones[difficulty].Coordinates;
        return new ContractorExtractionInfo(phase,
            phaseEndTime,
            zone.IsValid(EntityManager) ? GetNetCoordinates(zone) : NetCoordinates.Invalid,
            ent.Comp.ExtractionRange);
    }
}
