using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Medical.Injuries;

[RegisterComponent]
public sealed partial class PenlightComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2);

    [DataField]
    public List<ProtoId<ReagentPrototype>> Constricting = new();

    [DataField]
    public List<ProtoId<ReagentPrototype>> Dilating = new();
}

[Serializable, NetSerializable]
public sealed partial class PenlightDoAfterEvent : SimpleDoAfterEvent;
