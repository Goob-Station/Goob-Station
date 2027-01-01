// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Contractor;

/// <summary>
/// A difficulty tier of extraction zones for contractor contracts.
/// SS14 has no areas, so the zones are defined by the station beacons that mark them.
/// </summary>
[Prototype]
public sealed partial class ContractorDifficultyPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Player-facing name of the tier.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Position of the tier from the easiest to the hardest. Harder tiers always pay more.
    /// </summary>
    [DataField(required: true)]
    public int Order;

    /// <summary>
    /// Completing a full set of contracts at this tier pays at least this many telecrystals in total.
    /// </summary>
    [DataField(required: true)]
    public int TotalReward;

    /// <summary>
    /// Beacons that can mark an extraction zone of this tier.
    /// </summary>
    [DataField(required: true)]
    public HashSet<EntProtoId> Beacons = new();
}
