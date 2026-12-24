using Content.Shared.Alert;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.Emoting.Duo;

[Prototype]
public sealed partial class DuoEmotePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId AcceptName;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField(required: true)]
    public ProtoId<AlertPrototype> Alert;

    [DataField]
    public int Priority;

    [DataField]
    public float Range = 1.5f;

    [DataField]
    public int FreeHands = 1;

    [DataField]
    public TimeSpan Timeout = TimeSpan.FromSeconds(6);

    [DataField(required: true)]
    public LocId OfferMessage;

    [DataField(required: true)]
    public LocId OfferPopup;

    [DataField]
    public LocId? AcceptMessage;

    [DataField]
    public LocId? AllHandsMessage;

    [DataField]
    public int AllHandsFreeHands = 2;

    [DataField]
    public LocId? RetractMessage;

    [DataField]
    public LocId? ExpireMessage;

    [DataField]
    public SoundSpecifier? Sound;

    [DataField]
    public List<DuoEmoteChoice> Choices = new();

    [DataField]
    public DuoEmotePiggyback? Piggyback;

    [DataField]
    public bool GiveItem;

    [DataField]
    public bool Grouped = true;
}

[DataDefinition]
public sealed partial class DuoEmoteChoice
{
    [DataField(required: true)]
    public string Id = string.Empty;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField(required: true)]
    public LocId Message;
}

[DataDefinition]
public sealed partial class DuoEmotePiggyback
{
    [DataField]
    public bool OffererRides = true;
}
