using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Power.PTL;

[Serializable, NetSerializable]
public enum PTLUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum PTLPowerUnit : byte
{
    Watt,
    Kilowatt,
    Megawatt,
    Gigawatt,
}

public static class PTLPowerUnitExtensions
{
    public static double Multiplier(this PTLPowerUnit unit)
    {
        return unit switch
        {
            PTLPowerUnit.Kilowatt => 1e3,
            PTLPowerUnit.Megawatt => 1e6,
            PTLPowerUnit.Gigawatt => 1e9,
            _ => 1,
        };
    }
}

[Serializable, NetSerializable]
public sealed class PTLBoundUserInterfaceState(
    double charge,
    double capacity,
    double gridSurplus,
    bool inputEnabled,
    bool inputting,
    double inputPulling,
    int inputNumber,
    PTLPowerUnit inputUnit,
    bool outputEnabled,
    bool firing,
    bool obstructed,
    double outputLevel,
    int outputNumber,
    PTLPowerUnit outputUnit,
    double minimumOutput,
    double totalEarnings,
    double totalEnergy) : BoundUserInterfaceState
{
    public readonly double Charge = charge;
    public readonly double Capacity = capacity;
    public readonly double GridSurplus = gridSurplus;
    public readonly bool InputEnabled = inputEnabled;
    public readonly bool Inputting = inputting;
    public readonly double InputPulling = inputPulling;
    public readonly int InputNumber = inputNumber;
    public readonly PTLPowerUnit InputUnit = inputUnit;
    public readonly bool OutputEnabled = outputEnabled;
    public readonly bool Firing = firing;
    public readonly bool Obstructed = obstructed;
    public readonly double OutputLevel = outputLevel;
    public readonly int OutputNumber = outputNumber;
    public readonly PTLPowerUnit OutputUnit = outputUnit;
    public readonly double MinimumOutput = minimumOutput;
    public readonly double TotalEarnings = totalEarnings;
    public readonly double TotalEnergy = totalEnergy;
}

[Serializable, NetSerializable]
public sealed class PTLToggleInputMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class PTLToggleOutputMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class PTLSetInputMessage(int number, PTLPowerUnit unit) : BoundUserInterfaceMessage
{
    public readonly int Number = number;
    public readonly PTLPowerUnit Unit = unit;
}

[Serializable, NetSerializable]
public sealed class PTLSetOutputMessage(int number, PTLPowerUnit unit) : BoundUserInterfaceMessage
{
    public readonly int Number = number;
    public readonly PTLPowerUnit Unit = unit;
}
