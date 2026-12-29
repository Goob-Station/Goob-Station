using Robust.Client.GameObjects;
using Robust.Client.UserInterface;

namespace Content.Client.UserInterface.Controls;

public sealed partial class SimpleRadialMenu
{
    public RadialContainer? RootLayer { get; private set; }

    public RadialMenuButton CreateButton(RadialMenuOptionBase model)
    {
        return ConvertToButton(model,
            _entManager.System<SpriteSystem>(),
            new SimpleRadialMenuSettings(),
            model is RadialMenuNestedLayerOption);
    }

    public RadialContainer AddLayer(float radius = 100)
    {
        var container = new RadialContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            InitialRadius = radius,
            ReserveSpaceForHiddenChildren = false,
            Visible = false,
        };
        AddChild(container);
        return container;
    }

    public bool IsActiveLayer(Control layer)
    {
        return layer.Visible && layer.Parent == this;
    }
}
