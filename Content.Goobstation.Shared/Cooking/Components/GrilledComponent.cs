using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class GrilledComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Stage;

    [DataField]
    public TimeSpan Elapsed;

    [DataField]
    public string? BaseName;

    [DataField]
    public string? BaseDescription;

    [DataField]
    public List<TimeSpan> StageTimes = new()
    {
        TimeSpan.FromSeconds(20),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromSeconds(80),
        TimeSpan.FromSeconds(100),
    };

    [DataField]
    public List<Color> StageColors = new()
    {
        Color.White,
        Color.FromHex("#F2DDC4"),
        Color.FromHex("#D9B48C"),
        Color.FromHex("#B08560"),
        Color.FromHex("#8A6446"),
    };
}
