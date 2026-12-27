// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Power.PTL;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class PTLComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool InputEnabled;

    [DataField, AutoNetworkedField]
    public bool OutputEnabled;

    [DataField]
    public int InputNumber;

    [DataField]
    public PTLPowerUnit InputUnit = PTLPowerUnit.Megawatt;

    [DataField]
    public int OutputNumber = 1;

    [DataField]
    public PTLPowerUnit OutputUnit = PTLPowerUnit.Megawatt;

    [DataField]
    public int MaxSetpointNumber = 999;

    [DataField]
    public double Charge;

    [DataField]
    public double Capacity = 2e12;

    [DataField]
    public double MinimumOutput = 1e6;

    [ViewVariables]
    public double InputPulling;

    [ViewVariables]
    public double GridSurplus;

    [ViewVariables]
    public double OutputLevel;

    [ViewVariables]
    public bool Inputting;

    [DataField, AutoNetworkedField]
    public bool InputActive;

    [DataField, AutoNetworkedField]
    public bool Firing;

    [DataField, AutoNetworkedField]
    public int ChargeLevel;

    [DataField]
    public TimeSpan ChargeDisplayTime = TimeSpan.FromMinutes(1);

    [DataField, AutoNetworkedField]
    public bool ReversedFiring;

    [ViewVariables]
    public bool Obstructed;

    [DataField]
    public TimeSpan ProcessInterval = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public TimeSpan NextProcess = TimeSpan.Zero;

    [DataField]
    public double MaxCreditsPerSecond = 100;

    [DataField]
    public double CreditHalfPower = 30e6;

    [DataField]
    public double PayoutThreshold = 200;

    [DataField]
    public Dictionary<ProtoId<CargoAccountPrototype>, double> PayoutDistribution = new()
    {
        { "Engineering", 0.75 },
        { "Cargo", 0.25 },
    };

    [DataField]
    public double UnsentEarnings;

    [DataField]
    public double TotalEarnings;

    [DataField]
    public double TotalEnergy;

    [DataField]
    public double BeamDamagePowerReference = 1e6;

    [DataField]
    public float MaxBeamDamageMultiplier = 20f;

    [DataField]
    public double EyeDamageThreshold = 5e6;

    [DataField]
    public float MaxFlashRange = 8f;

    [DataField]
    public float MaxFlashIntensity = 3f;

    [DataField]
    public float FlashProtectionLevel = 2f;

    [DataField]
    public TimeSpan FlashDurationPerIntensity = TimeSpan.FromSeconds(2);

    [DataField]
    public double RadiationThreshold = 30e6;

    [DataField]
    public float RadiationPerThreshold = 1f;

    [DataField]
    public SoundSpecifier InputToggleSound = new SoundPathSpecifier("/Audio/Machines/machine_switch.ogg");

    [DataField]
    public SoundSpecifier OutputToggleSound = new SoundPathSpecifier("/Audio/Effects/tesla_consume.ogg");

    [DataField]
    public SoundSpecifier DepletedSound = new SoundPathSpecifier("/Audio/Machines/twobeep.ogg");
}
