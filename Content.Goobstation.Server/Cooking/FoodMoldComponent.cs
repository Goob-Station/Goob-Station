namespace Content.Goobstation.Server.Cooking;

[RegisterComponent]
public sealed partial class FoodMoldComponent : Component
{
    [DataField]
    public bool Enabled = true;
}
