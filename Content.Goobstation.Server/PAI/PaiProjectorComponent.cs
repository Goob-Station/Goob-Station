using Content.Goobstation.Shared.PAI;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Server.PAI;

[RegisterComponent]
public sealed partial class PaiProjectorComponent : Component
{
    [DataField]
    public EntProtoId HologramPrototype = "PaiHologram";

    [DataField]
    public ProtoId<PaiChassisPrototype> Chassis = "Repairbot";

    [DataField]
    public Color ProjectionColor = Color.FromHex("#6adaff");

    [DataField]
    public int LeashRange = 9;

    [DataField]
    public int MinLeashRange = 3;

    [DataField]
    public int MaxLeashRange = 9;

    [DataField]
    public bool HoloformAllowed = true;

    [DataField]
    public string Directives = string.Empty;

    [DataField]
    public int MaxDirectivesLength = 500;

    [DataField]
    public float MaxHealth = 20f;

    [DataField]
    public float Health = 20f;

    [DataField]
    public float HealthRegen = 1.25f;

    [DataField]
    public float DisruptStaminaThreshold = 10f;

    [DataField]
    public TimeSpan ToggleCooldown = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan DisruptCooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier ProjectSound = new SoundPathSpecifier("/Audio/Machines/high_tech_confirm.ogg");

    [DataField]
    public EntProtoId ToggleAction = "ActionPaiToggleHoloform";

    [DataField]
    public EntProtoId ChassisAction = "ActionPaiChooseChassis";

    [DataField]
    public EntProtoId DirectivesAction = "ActionPaiReadDirectives";

    [DataField]
    public EntityUid? ToggleActionEntity;

    [DataField]
    public EntityUid? ChassisActionEntity;

    [DataField]
    public EntityUid? DirectivesActionEntity;

    [DataField]
    public float LightRadius = 3f;

    [DataField]
    public float LightEnergy = 1f;

    [DataField]
    public EntProtoId HostScannerPrototype = "PaiHostScanner";

    [ViewVariables]
    public EntityUid? HostScanner;

    [ViewVariables]
    public bool LightOn;

    [ViewVariables]
    public EntityUid? Hologram;

    [ViewVariables]
    public bool Broken;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    public TimeSpan HealthUpdated;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    public TimeSpan NextToggle;
}
