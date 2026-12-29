using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.PAI;

[Prototype]
public sealed partial class PaiChassisPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public ResPath Sprite = new("/Textures/_Goobstation/Mobs/Silicon/pai_hologram.rsi");

    [DataField(required: true)]
    public string State = string.Empty;

    [DataField]
    public string? MovingState;

    [DataField]
    public string? RestState;

    [DataField]
    public bool Carriable;

    [DataField]
    public string? HeldPrefix;
}
