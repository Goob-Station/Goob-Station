using Robust.Shared.Audio;
using Robust.Shared.Serialization;
using Content.Shared.DoAfter;

namespace Content.Goobstation.Shared.Medical.Injuries;

[RegisterComponent]
public sealed partial class HandTreatableTraumaComponent : Component
{
    [DataField(required: true)]
    public LocId Verb;

    [DataField(required: true)]
    public LocId StartPopup;

    [DataField]
    public LocId? SuccessPopup;

    [DataField]
    public LocId? FailPopup;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan SelfDelay = TimeSpan.FromSeconds(6);

    [DataField]
    public float SelfFailChance;

    [DataField]
    public float Pain;

    [DataField]
    public bool HoldsPressure;

    [DataField]
    public SoundSpecifier? Sound;
}

[Serializable, NetSerializable]
public sealed partial class HandTreatTraumaDoAfterEvent : DoAfterEvent
{
    [DataField]
    public NetEntity Trauma;

    private HandTreatTraumaDoAfterEvent()
    {
    }

    public HandTreatTraumaDoAfterEvent(NetEntity trauma)
    {
        Trauma = trauma;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }

    public override bool IsDuplicate(DoAfterEvent other)
    {
        return other is HandTreatTraumaDoAfterEvent treat && treat.Trauma == Trauma;
    }
}
