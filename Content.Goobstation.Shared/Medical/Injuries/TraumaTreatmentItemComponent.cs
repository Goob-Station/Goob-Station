using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared.Body.Part;
using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Medical.Injuries;

[RegisterComponent]
public sealed partial class TraumaTreatmentItemComponent : Component
{
    [DataField(required: true)]
    public ProtoId<TraumaTypePrototype> TraumaType;

    [DataField]
    public List<BodyPartType> AllowedParts = new();

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(4);

    [DataField]
    public float SelfDelayMultiplier = 2f;

    [DataField]
    public bool Cast;

    [DataField]
    public bool RemovesTrauma;

    [DataField]
    public bool Consumed = true;

    [DataField]
    public float Pain;

    [DataField(required: true)]
    public LocId NothingPopup;

    [DataField(required: true)]
    public LocId StartPopup;

    [DataField(required: true)]
    public LocId SuccessPopup;

    [DataField]
    public SoundSpecifier? StartSound;

    [DataField]
    public SoundSpecifier? EndSound;
}

[RegisterComponent]
public sealed partial class StabilizedTraumaComponent : Component;

[Serializable, NetSerializable]
public sealed partial class TraumaTreatmentItemDoAfterEvent : SimpleDoAfterEvent;
