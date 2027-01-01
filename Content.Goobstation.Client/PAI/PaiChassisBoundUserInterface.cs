using Content.Client.UserInterface.Controls;
using Content.Goobstation.Shared.PAI;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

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

        _menu = this.CreateWindow<SimpleRadialMenu>();
        PaiChassisMenu.Open(_menu, _prototype, Select);
    }

    private void Select(ProtoId<PaiChassisPrototype> chassis)
    {
        SendMessage(new PaiSelectChassisMessage(chassis));
    }
}
