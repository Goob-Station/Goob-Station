using Content.Shared.Humanoid.Markings;
using Robust.Shared.Utility;

namespace Content.Shared.Humanoid.Prototypes;

public sealed partial class SpeciesPrototype
{
    [DataField]
    public SpriteSpecifier? InteractionHandSprite { get; private set; }

    /// <summary>Facing overrides for marking tiles in character creation.</summary>
    [DataField]
    public Dictionary<MarkingCategories, Direction> MarkingPreviewDirections { get; private set; } = new();
}
