using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Economy;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class VendingPriceComponent : Component
{
    [DataField]
    public float Multiplier = 0.5f;

    [DataField]
    public int MinimumPrice = 2;

    [DataField, AutoNetworkedField]
    public Dictionary<string, int> Prices = new();
}
