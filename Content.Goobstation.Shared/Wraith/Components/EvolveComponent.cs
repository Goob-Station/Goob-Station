using Content.Shared._White.RadialSelector;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Wraith.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class EvolveComponent : Component
{
    /// <summary>
    /// Used in UI. The evolutions that you can choose from.
    /// </summary>
    [DataField(required: true)]
    public List<RadialSelectorEntry> AvailableEvolutions = new();

    /// <summary>
    /// The corpses required from AbsorbCorpse in order to evolve
    /// </summary>
    [DataField]
    public int CorpsesRequired = 6;

    [ViewVariables]
    public EntityUid? ActionEnt;

    [ViewVariables]
    public EntProtoId ActionId = "ActionEvolve";

    /// <summary>
    /// The message announced to everyone for each evolution path.
    /// </summary>
    [DataField]
    public Dictionary<EntProtoId, LocId> Announcements = new();

    [DataField]
    public SoundSpecifier AnnouncementSound = new SoundPathSpecifier("/Audio/_Goobstation/Wraith/Ambience/Void_Hisses.ogg");

    [DataField]
    public Color AnnouncementColor = Color.Pink;
}

/// <summary>
/// Raised when attempting to evolve.
/// </summary>
[ByRefEvent]
public record struct WraithEvolveAttemptEvent(int CorpsesRequired, bool Cancelled = false);
