using Content.Goobstation.Shared.MaterialDispenser;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.MaterialDispenser;

public sealed partial class GlobalSiloBoundUserInterface : BoundUserInterface
{
    private GlobalSiloWindow? _window;

    public GlobalSiloBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<GlobalSiloWindow>();
        _window.OnSetPrice += (material, price) => SendMessage(new GlobalSiloSetPriceMessage(material, price));
        _window.OnEject += (material, sheets) => SendMessage(new GlobalSiloEjectMessage(material, sheets));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is GlobalSiloBuiState silo)
            _window?.UpdateState(silo);
    }
}
