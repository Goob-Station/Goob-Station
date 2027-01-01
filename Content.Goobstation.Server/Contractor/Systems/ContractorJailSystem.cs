// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Numerics;
using Content.Goobstation.Common.BlockTeleport;
using Content.Goobstation.Common.Contractor;
using Content.Goobstation.Common.Effects;
using Content.Goobstation.Server.Contractor.Components;
using Content.Goobstation.Shared.Teleportation.Systems;
using Content.Server.Administration.Logs;
using Content.Server.Antag;
using Content.Server.Shuttles.Systems;
using Content.Shared.Database;
using Content.Shared.EntityTable;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Polymorph;
using Content.Shared.Stunnable;
using JetBrains.Annotations;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using LegacyStatusEffectsSystem = Content.Shared.StatusEffect.StatusEffectsSystem;
using StatusEffectsSystem = Content.Shared.StatusEffectNew.StatusEffectsSystem;

namespace Content.Goobstation.Server.Contractor.Systems;

/// <summary>
/// Holds the kidnapped targets of contractors in the Syndicate jail and returns them to the station with their belongings.
/// </summary>
public sealed partial class ContractorJailSystem : EntitySystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private EmergencyShuttleSystem _emergencyShuttle = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private LegacyStatusEffectsSystem _legacyStatusEffects = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private MapSystem _map = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SparksSystem _sparks = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private TeleportSystem _teleport = default!;
    [Dependency] private TransformSystem _transform = default!;

    /// <summary>
    /// Container in the storage with everything that is returned in the closet.
    /// </summary>
    private const string BelongingsContainer = "contractor_jail_belongings";

    /// <summary>
    /// Container in the storage with the implants that are put back into the prisoner.
    /// </summary>
    private const string ImplantsContainer = "contractor_jail_implants";

    private static readonly EntProtoId Dizziness = "StatusEffectWoozy";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ContractorPrisonerComponent, PolymorphedEvent>(OnPolymorphed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ContractorJailComponent>();
        while (query.MoveNext(out var uid, out var jail))
        {
            // Not occupied yet.
            if (jail.JailMap == null)
                continue;

            if (jail.CleanupTime is { } cleanupTime)
            {
                if (_timing.CurTime >= cleanupTime)
                {
                    QueueDel(jail.JailMap);
                    QueueDel(Transform(jail.Storage).MapUid);
                    QueueDel(uid);
                }

                continue;
            }

            UpdateMessages((uid, jail));

            if (_timing.CurTime >= jail.ReturnTime
                || jail.ReturnOnEvacuation && _emergencyShuttle.EmergencyShuttleArrived)
                TryReturn((uid, jail));
        }
    }

    private void OnPolymorphed(Entity<ContractorPrisonerComponent> ent, ref PolymorphedEvent args)
    {
        // The event is raised on both entities.
        if (args.OldEntity != ent.Owner || !TryComp<ContractorJailComponent>(ent.Comp.Jail, out var jail))
            return;

        var jailUid = ent.Comp.Jail;
        RemComp<ContractorPrisonerComponent>(ent);
        RemComp<BlockTeleportComponent>(ent);
        SetPrisoner((jailUid, jail), args.NewEntity);
    }

    /// <summary>
    /// Sends a body to a new jail and returns it after a while.
    /// </summary>
    /// <param name="body">The prisoner, dead or alive.</param>
    /// <param name="jailPrototype">An entity with <see cref="ContractorJailComponent"/>.</param>
    /// <param name="portal">Where the prisoner is taken from. Things that cannot be confiscated are left here.</param>
    /// <param name="zone">Center of the area to return the prisoner to.</param>
    /// <param name="zoneRange">Radius of the area to return the prisoner to.</param>
    /// <param name="station">Station to return the prisoner to if the area is not suitable.</param>
    /// <returns>False if the body is already a prisoner or the jail could not be loaded. Nothing changes in this case.</returns>
    [PublicAPI]
    public bool TryImprison(
        EntityUid body,
        EntProtoId jailPrototype,
        EntityCoordinates portal,
        EntityCoordinates zone,
        float zoneRange,
        EntityUid? station)
    {
        if (TerminatingOrDeleted(body) || HasComp<ContractorPrisonerComponent>(body))
            return false;

        var jailUid = Spawn(jailPrototype);
        var jail = new Entity<ContractorJailComponent>(jailUid, Comp<ContractorJailComponent>(jailUid));

        if (!TryLoadJail(jail, out var cell))
        {
            Del(jailUid);
            return false;
        }

        jail.Comp.PortalCoordinates = portal;
        jail.Comp.ZoneCoordinates = zone;
        jail.Comp.ZoneRange = zoneRange;
        jail.Comp.Station = station;
        jail.Comp.ArrivalTime = _timing.CurTime;
        jail.Comp.ReturnTime = _timing.CurTime + jail.Comp.Duration;

        _audio.PlayPvs(jail.Comp.DepartureSound, portal);
        _sparks.DoSparks(portal, 4, 4);

        // Still at the portal, so that nothing that drops gets lost in the jail.
        ReleaseBody(body);
        ConfiscateBelongings(jail, body);

        _teleport.TeleportSingle(body, cell, predicted: false, force: true);
        SetPrisoner(jail, body);
        AddPrisonerProperty(jail, body);
        _audio.PlayPvs(jail.Comp.ArrivalSound, cell);

        if (_mobState.IsDead(body))
            return true;

        ProvideBreathing(jail, body);
        Stabilize(jail, body);
        _stun.TryUpdateParalyzeDuration(body, jail.Comp.ArrivalParalyzeTime);
        _legacyStatusEffects.TryAddStatusEffect<TemporaryBlindnessComponent>(body,
            TemporaryBlindnessSystem.BlindingStatusEffect,
            jail.Comp.ArrivalBlindnessTime,
            true);
        return true;
    }

    /// <summary>
    /// Loads a separate copy of the jail and the storage for belongings.
    /// </summary>
    private bool TryLoadJail(Entity<ContractorJailComponent> ent, out EntityCoordinates cell)
    {
        cell = EntityCoordinates.Invalid;

        var path = _random.Pick(ent.Comp.Maps);
        var options = DeserializationOptions.Default with { InitializeMaps = true };
        if (!_mapLoader.TryLoadMap(path, out var map, out var grids, options))
        {
            Log.Error($"Failed to load the jail map {path}.");
            return false;
        }

        if (grids.Count != 1)
        {
            Log.Error($"The jail map {path} has to contain exactly one grid.");
            Del(map.Value);
            return false;
        }

        var grid = grids.First();

        var storageMap = _map.CreateMap();
        _map.SetPaused(storageMap, true);

        ent.Comp.JailMap = map.Value;
        ent.Comp.Storage = SpawnAtPosition(null, new EntityCoordinates(storageMap, Vector2.Zero));
        _container.EnsureContainer<Container>(ent.Comp.Storage, BelongingsContainer);
        _container.EnsureContainer<Container>(ent.Comp.Storage, ImplantsContainer);
        cell = new EntityCoordinates(grid, grid.Comp.LocalAABB.Center);
        return true;
    }

    private void SetPrisoner(Entity<ContractorJailComponent> ent, EntityUid body)
    {
        ent.Comp.Prisoner = body;
        ent.Comp.PrisonerProperty.Add(body);
        EnsureComp<ContractorPrisonerComponent>(body).Jail = ent;
        // Added after the arrival, it would block the way into the jail as well.
        EnsureComp<BlockTeleportComponent>(body);
    }

    private void UpdateMessages(Entity<ContractorJailComponent> ent)
    {
        if (ent.Comp.NextMessage >= ent.Comp.Messages.Count)
            return;

        var message = ent.Comp.Messages[ent.Comp.NextMessage];
        if (_timing.CurTime < ent.Comp.ArrivalTime + message.Delay)
            return;

        ent.Comp.NextMessage++;
        if (ent.Comp.Prisoner is { } prisoner && !TerminatingOrDeleted(prisoner))
            _antag.SendBriefing(prisoner, Loc.GetString(message.Text), Color.Crimson, null);
    }

    /// <summary>
    /// Returns the prisoner and their belongings to the station and removes the jail.
    /// </summary>
    private void TryReturn(Entity<ContractorJailComponent> ent)
    {
        // Set first, so that an error does not repeat every tick.
        ent.Comp.ReturnTime = _timing.CurTime + ent.Comp.ReturnRetryDelay;
        ent.Comp.ReturnOnEvacuation = false;

        if (!TryGetReturnCoordinates(ent, out var coordinates))
        {
            Log.Warning($"Found no place to return {ToPrettyString(ent.Comp.Prisoner)} to.");
            return;
        }

        // The prisoner could have been gibbed or found a way out. They are left alone in this case.
        EntityUid? prisoner = null;
        if (ent.Comp.Prisoner is { } body && !TerminatingOrDeleted(body))
        {
            RemComp<ContractorPrisonerComponent>(body);
            RemComp<BlockTeleportComponent>(body);

            foreach (var implant in _container.GetContainer(ent.Comp.Storage, ImplantsContainer).ContainedEntities.ToArray())
            {
                _implant.ForceImplant(body, implant);
            }

            if (Transform(body).MapUid == ent.Comp.JailMap)
                prisoner = body;
        }

        var closet = SpawnAtPosition(ent.Comp.Closet, coordinates);

        if (prisoner != null)
        {
            ReleaseBody(prisoner.Value);
            Strip(ent, prisoner.Value, _ => { });
            RemoveForeignClothes(ent, prisoner.Value);
        }

        ReturnBelongings(ent, prisoner, closet);

        var hasSouvenir = false;
        if (prisoner != null)
        {
            hasSouvenir = TryLeaveSouvenir(ent, closet);
            _teleport.TeleportSingle(prisoner.Value, coordinates, predicted: false, force: true);
            PutInCloset(prisoner.Value, closet);
        }

        // Everything worth keeping was moved out by now.
        ent.Comp.CleanupTime = _timing.CurTime + ent.Comp.CleanupDelay;

        _sparks.DoSparks(coordinates, 4, 4);
        _audio.PlayPvs(ent.Comp.ArrivalSound, coordinates);
        _adminLog.Add(LogType.Teleport,
            LogImpact.Medium,
            $"{ToPrettyString(ent.Comp.Prisoner):target} was returned from the Syndicate jail to {coordinates}");

        if (prisoner != null && !_mobState.IsDead(prisoner.Value))
        {
            Injure(ent, prisoner.Value);
            _stun.TryUpdateParalyzeDuration(prisoner.Value, ent.Comp.ReturnParalyzeTime);
            _statusEffects.TryAddStatusEffectDuration(prisoner.Value, Dizziness, ent.Comp.ReturnDizzinessTime);
            _antag.SendBriefing(prisoner.Value, Loc.GetString(ent.Comp.ReturnMessage), Color.Crimson, null);

            if (hasSouvenir)
                _antag.SendBriefing(prisoner.Value, Loc.GetString("contractor-jail-message-souvenir"), Color.Crimson, null);
        }

        var ev = new ContractorPrisonerReturnedEvent(prisoner);
        RaiseLocalEvent(ent, ref ev);
    }

    private bool TryLeaveSouvenir(Entity<ContractorJailComponent> ent, EntityUid closet)
    {
        var spawned = false;
        foreach (var souvenir in _entityTable.GetSpawns(ent.Comp.Souvenirs))
        {
            PutInCloset(SpawnAtPosition(souvenir, Transform(closet).Coordinates), closet);
            spawned = true;
        }

        return spawned;
    }
}
