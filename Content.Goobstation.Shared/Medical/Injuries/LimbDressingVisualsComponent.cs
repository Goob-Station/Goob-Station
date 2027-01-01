using Content.Shared.Humanoid;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Medical.Injuries;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class LimbDressingVisualsComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public Dictionary<HumanoidVisualLayers, LimbDressing> Dressings = new();

    [ViewVariables]
    public List<string> Layers = new();
}

[Flags, Serializable, NetSerializable]
public enum LimbDressing : byte
{
    None = 0,
    Gauze = 1 << 0,
    BloodyGauze = 1 << 1,
    Splint = 1 << 2,
    Cast = 1 << 3,
}
