using System.Linq;
using Content.Client.UserInterface.Controls;
using Content.Goobstation.Shared.PAI;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Goobstation.Client.PAI;

public static class PaiChassisMenu
{
    public static void Open(SimpleRadialMenu menu, IPrototypeManager prototype, Action<ProtoId<PaiChassisPrototype>> select)
    {
        var options = new List<RadialMenuOptionBase>();
        foreach (var chassis in prototype.EnumeratePrototypes<PaiChassisPrototype>().OrderBy(c => Loc.GetString(c.Name)))
        {
            options.Add(new RadialMenuActionOption<ProtoId<PaiChassisPrototype>>(select, chassis.ID)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Rsi(chassis.Sprite, chassis.State)),
                ToolTip = Loc.GetString(chassis.Name),
            });
        }

        menu.SetButtons(options, new SimpleRadialMenuSettings { DefaultContainerRadius = 160 });
        menu.OpenOverMouseScreenPosition();
    }
}
