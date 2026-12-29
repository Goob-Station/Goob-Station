using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class DeepFriedComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Stage;

    [DataField]
    public TimeSpan FryTime;

    [DataField]
    public List<Color> StageColors = new()
    {
        Color.White,
        Color.FromHex("#E6B87A"),
        Color.FromHex("#B97A45"),
        Color.FromHex("#6E4425"),
    };
}
