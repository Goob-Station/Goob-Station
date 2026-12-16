using Content.Goobstation.Shared.Lavaland.EntityShapes.Shapes;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Lavaland.EntityShapes;

/// <summary>
/// Contains one or multiple EntityShapes to create a pattern.
/// </summary>
[Prototype]
public sealed partial class EntityShapePrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public EntityShape Shape = default!;
}
