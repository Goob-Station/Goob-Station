// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Server.Contractor.Systems;
using Content.Shared.Damage;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.Inventory;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.Utility;

namespace Content.Goobstation.Server.Contractor.Components;

/// <summary>
/// Keeps track of a single prisoner of the Syndicate. Every prisoner gets their own copy of the jail map.
/// Lives on a separate entity, so the prisoner and their belongings are returned
/// even if the contractor, the uplink or the body of the prisoner is gone.
/// </summary>
[RegisterComponent, Access(typeof(ContractorJailSystem))]
[AutoGenerateComponentPause]
public sealed partial class ContractorJailComponent : Component
{
    /// <summary>
    /// Maps to pick a random one from for every prisoner.
    /// Each has a single grid, the prisoner arrives in the middle of it.
    /// </summary>
    [DataField(required: true)]
    public List<ResPath> Maps = new();

    /// <summary>
    /// How long the prisoner is held.
    /// </summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(4);

    /// <summary>
    /// Whether the prisoner is returned ahead of time once the emergency shuttle docks,
    /// so that a kidnapping does not make them miss the evacuation.
    /// </summary>
    [DataField]
    public bool ReturnOnEvacuation = true;

    /// <summary>
    /// Delay before the next attempt if there was nowhere to return the prisoner to.
    /// </summary>
    [DataField]
    public TimeSpan ReturnRetryDelay = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long the empty jail exists after the return. The client of the prisoner has to leave it first,
    /// otherwise it receives updates for a grid that is already deleted.
    /// </summary>
    [DataField]
    public TimeSpan CleanupDelay = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// Container the prisoner and their belongings are returned in. Must not be locked.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Closet;

    /// <summary>
    /// Slots the prisoner may keep their clothes in.
    /// </summary>
    [DataField]
    public SlotFlags KeptSlots = SlotFlags.INNERCLOTHING | SlotFlags.FEET;

    /// <summary>
    /// Implants that would let the prisoner escape or call for help. They are taken for the time of the sentence.
    /// </summary>
    [DataField]
    public HashSet<EntProtoId> ConfiscatedImplants = new();

    /// <summary>
    /// Mask given to those who cannot breathe the air of the jail.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId BreathMask;

    /// <summary>
    /// Gas tanks to choose from for those who cannot breathe the air of the jail.
    /// </summary>
    [DataField]
    public List<EntProtoId> GasTanks = new();

    /// <summary>
    /// A living prisoner is healed until their damage is below this fraction of the critical threshold.
    /// </summary>
    [DataField]
    public float StabilizedDamageFraction = 0.5f;

    /// <summary>
    /// How long the prisoner is paralyzed after the arrival.
    /// </summary>
    [DataField]
    public TimeSpan ArrivalParalyzeTime = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long the prisoner is blind after the arrival.
    /// </summary>
    [DataField]
    public TimeSpan ArrivalBlindnessTime = TimeSpan.FromSeconds(35);

    /// <summary>
    /// Messages shown to the prisoner, ordered by their delay.
    /// </summary>
    [DataField]
    public List<ContractorJailMessage> Messages = new();

    /// <summary>
    /// Message shown to the prisoner when they are returned.
    /// </summary>
    [DataField(required: true)]
    public LocId ReturnMessage;

    /// <summary>
    /// What the kidnappers may leave to the prisoner as an apology.
    /// </summary>
    [DataField]
    public EntityTableSelector? Souvenirs;

    /// <summary>
    /// Traces of the interrogation.
    /// </summary>
    [DataField]
    public DamageSpecifier ReturnDamage = new();

    /// <summary>
    /// The interrogation never brings the damage above this fraction of the critical threshold.
    /// </summary>
    [DataField]
    public float MaxReturnDamageFraction = 0.8f;

    /// <summary>
    /// How long the prisoner is paralyzed after the return.
    /// </summary>
    [DataField]
    public TimeSpan ReturnParalyzeTime = TimeSpan.FromSeconds(3);

    /// <summary>
    /// How long the prisoner is dizzy after the return.
    /// </summary>
    [DataField]
    public TimeSpan ReturnDizzinessTime = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Played where the prisoner disappears from.
    /// </summary>
    [DataField]
    public SoundSpecifier DepartureSound = new SoundPathSpecifier("/Audio/Effects/teleport_departure.ogg");

    /// <summary>
    /// Played where the prisoner appears.
    /// </summary>
    [DataField]
    public SoundSpecifier ArrivalSound = new SoundPathSpecifier("/Audio/Effects/teleport_arrival.ogg");

    /// <summary>
    /// Body of the prisoner.
    /// </summary>
    [DataField]
    public EntityUid? Prisoner;

    /// <summary>
    /// The loaded copy of the jail.
    /// </summary>
    [DataField]
    public EntityUid? JailMap;

    /// <summary>
    /// Entity with the containers for the belongings. Lies on its own paused map,
    /// so that food does not rot and grenades do not go off. The map itself must not have them: maps are sent to every client, and those that already know the items
    /// fail to initialize a map that contains them.
    /// </summary>
    [DataField]
    public EntityUid Storage;

    /// <summary>
    /// The prisoner and everything they were left with, including the contents of their body and clothes.
    /// Nothing else leaves the jail, not even things made out of its furniture.
    /// </summary>
    [DataField]
    public HashSet<EntityUid> PrisonerProperty = new();

    /// <summary>
    /// Where the prisoner was taken from.
    /// </summary>
    [DataField]
    public EntityCoordinates PortalCoordinates;

    /// <summary>
    /// Center of the area the prisoner should be returned to.
    /// </summary>
    [DataField]
    public EntityCoordinates ZoneCoordinates;

    /// <summary>
    /// Radius of the area the prisoner should be returned to.
    /// </summary>
    [DataField]
    public float ZoneRange;

    /// <summary>
    /// Station the prisoner is returned to if the area is not safe anymore.
    /// </summary>
    [DataField]
    public EntityUid? Station;

    /// <summary>
    /// When the prisoner arrived.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ArrivalTime;

    /// <summary>
    /// When the prisoner is returned.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ReturnTime;

    /// <summary>
    /// When the empty jail is deleted. Null while the prisoner is not returned.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? CleanupTime;

    /// <summary>
    /// Index of the next message.
    /// </summary>
    [DataField]
    public int NextMessage;
}
