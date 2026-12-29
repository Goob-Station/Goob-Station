using Content.Shared.VendingMachines;

namespace Content.Client._Funkystation.VendingMachines.UI;

public sealed partial class VendingMachineKeypadMenu
{
    public event Action? OnGoobCoinReturn;

    public Func<VendingMachineInventoryEntry, int?>? GoobGetPrice;

    private List<VendingMachineInventoryEntry> _goobInventory = new();

    public void GoobSetPricing(bool priced, int? credit)
    {
        GoobPriceBox.Visible = priced;
        GoobCreditBox.Visible = credit != null;
        GoobCreditLabel.Text = Loc.GetString("vending-machine-keypad-price-tag", ("price", credit ?? 0));
        GoobReturnButton.Disabled = credit is not > 0;
        GoobUpdatePriceScreen();
    }

    private void GoobUpdatePriceScreen()
    {
        if (!GoobPriceBox.Visible)
            return;

        if (_bufferLetter is not { } letter || _bufferNumber is not { } number)
        {
            GoobPriceLabel.Text = "---";
            return;
        }

        var index = (letter - 'A') * 10 + number;
        if (index < 0 || index >= _goobInventory.Count)
        {
            GoobPriceLabel.Text = "---";
            return;
        }

        GoobPriceLabel.Text = GoobGetPrice?.Invoke(_goobInventory[index]) is > 0 and var price
            ? Loc.GetString("vending-machine-keypad-price-tag", ("price", price))
            : Loc.GetString("vending-machine-keypad-free");
    }
}
