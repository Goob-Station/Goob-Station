using Content.Goobstation.Shared.Cooking.Prototypes;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CookingApplianceComponent : Component
{
    [DataField(required: true)]
    public ProtoId<CookingMethodPrototype> Method;

    [DataField]
    public string? Container;

    [DataField]
    public int MaxItems = 4;

    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;

    [DataField]
    public bool RequiresPower = true;

    [DataField]
    public bool Toggleable = true;

    [DataField, AutoNetworkedField]
    public bool Enabled;

    [DataField]
    public bool AutoOff;

    [DataField]
    public bool EjectResults;

    [DataField]
    public float SpeedMultiplier = 1f;

    [DataField]
    public EntProtoId BurntResult = "FoodBadRecipe";

    [DataField]
    public TimeSpan BurnTime = TimeSpan.FromSeconds(30);

    [DataField]
    public bool BurnUncookable = true;

    [DataField]
    public bool GrillUncookable;

    [DataField]
    public ProtoId<ReagentPrototype> GrillReagent = "Char";

    [DataField]
    public FixedPoint2 GrillReagentPerSecond = 0.5;

    [DataField]
    public SoundSpecifier? CookedSound = new SoundPathSpecifier("/Audio/Machines/ding.ogg");

    [DataField]
    public SoundSpecifier? BurntSound = new SoundPathSpecifier("/Audio/Effects/sizzle.ogg");

    [DataField]
    public SoundSpecifier? ToggleSound = new SoundPathSpecifier("/Audio/Machines/machine_switch.ogg");

    [DataField]
    public SoundSpecifier? ToggleOffSound;

    [DataField]
    public SoundSpecifier? InsertSound;

    [DataField]
    public SoundSpecifier? EjectSound;

    [ViewVariables]
    public EntityUid? ToggleStream;

    [ViewVariables]
    public EntityUid? ItemStream;

    [ViewVariables]
    public EntityUid? CookedStream;

    [DataField]
    public bool ShakeWhileCooking;

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;

    [DataField, AutoNetworkedField]
    public bool Cooking;
}

[Serializable, NetSerializable]
public enum CookingApplianceVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum CookingApplianceState : byte
{
    Off,
    On,
    Cooking,
}
