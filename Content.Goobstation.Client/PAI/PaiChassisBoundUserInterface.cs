using System.Linq;
using Content.Client.UserInterface.Controls;
using Content.Goobstation.Shared.PAI;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Goobstation.Client.PAI;

[UsedImplicitly]
public sealed partial class PaiChassisBoundUserInterface : BoundUserInterface
{
    [Dependency] private IPrototypeManager _prototype = default!;

    private SimpleRadialMenu? _menu;

    public PaiChassisBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        IoCManager.InjectDependencies(this);
    }

    protected override void Open()
    {
        base.Open();

        var options = new List<RadialMenuOptionBase>();
        foreach (var chassis in _prototype.EnumeratePrototypes<PaiChassisPrototype>().OrderBy(c => Loc.GetString(c.Name)))
        {
            options.Add(new RadialMenuActionOption<ProtoId<PaiChassisPrototype>>(Select, chassis.ID)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Rsi(chassis.Sprite, chassis.State)),
                ToolTip = Loc.GetString(chassis.Name),
            });
        }

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.SetButtons(options, new SimpleRadialMenuSettings { DefaultContainerRadius = 160 });
        _menu.OpenOverMouseScreenPosition();
    }

    private void Select(ProtoId<PaiChassisPrototype> chassis)
    {
        SendMessage(new PaiSelectChassisMessage(chassis));
    }
}
