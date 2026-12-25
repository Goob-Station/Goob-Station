using Content.Goobstation.Shared.Cooking.Prototypes;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class CookingPotComponent : Component
{
    [DataField]
    public ProtoId<CookingMethodPrototype> Method = "Pot";

    [DataField]
    public string Solution = "pot";

    [DataField]
    public string Container = "pot_ingredients";

    [DataField]
    public int MaxIngredients = 10;

    [DataField]
    public EntityWhitelist? Blacklist;

    [DataField]
    public float IngredientReagentMultiplier = 0.8f;

    [DataField]
    public int CustomMinIngredients = 4;

    [DataField]
    public ProtoId<ReagentPrototype> CustomWater = "Water";

    [DataField]
    public FixedPoint2 CustomWaterRequired = 30;

    [DataField]
    public FixedPoint2 CustomWaterUsed = 20;

    [DataField]
    public float CustomTemperature = 420f;

    [DataField]
    public SoundSpecifier? CookedSound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;
}
