using Content.Shared.Access;
using Content.Shared.Materials;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.MaterialDispenser;

[RegisterComponent]
public sealed partial class GlobalSiloComponent : Component
{
    [DataField]
    public Dictionary<ProtoId<MaterialPrototype>, int> Prices = new();

    [DataField]
    public Dictionary<ProtoId<MaterialPrototype>, int> BasePrices = new();

    [DataField]
    public float FallbackPriceDivisor = 7.5f;

    [DataField]
    public int MaxPrice = 1000;

    [DataField]
    public List<ProtoId<AccessLevelPrototype>> PriceEditAccess = new() { "Quartermaster" };

    [DataField]
    public List<ProtoId<AccessLevelPrototype>> EjectAccess = new() { "Cargo", "Quartermaster" };

    [DataField]
    public int MaxEjectSheets = 30;
}

[RegisterComponent]
public sealed partial class MaterialDispenserComponent : Component
{
    [DataField]
    public int MaxSheets = 50;

    [DataField]
    public SoundSpecifier DispenseSound = new SoundPathSpecifier("/Audio/Machines/circuitprinter.ogg");

    [DataField]
    public SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_sigh.ogg");
}

[Serializable, NetSerializable]
public enum GlobalSiloUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum MaterialDispenserUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed record MaterialStockEntry(ProtoId<MaterialPrototype> Material, int Sheets, int Price);

[Serializable, NetSerializable]
public sealed class GlobalSiloBuiState(List<MaterialStockEntry> stock, int maxPrice) : BoundUserInterfaceState
{
    public readonly List<MaterialStockEntry> Stock = stock;
    public readonly int MaxPrice = maxPrice;
}

[Serializable, NetSerializable]
public sealed class GlobalSiloSetPriceMessage(ProtoId<MaterialPrototype> material, int price) : BoundUserInterfaceMessage
{
    public readonly ProtoId<MaterialPrototype> Material = material;
    public readonly int Price = price;
}

[Serializable, NetSerializable]
public sealed class GlobalSiloEjectMessage(ProtoId<MaterialPrototype> material, int sheets) : BoundUserInterfaceMessage
{
    public readonly ProtoId<MaterialPrototype> Material = material;
    public readonly int Sheets = sheets;
}

[Serializable, NetSerializable]
public sealed class MaterialDispenserBuiState(bool linked, List<MaterialStockEntry> stock, int credit) : BoundUserInterfaceState
{
    public readonly bool Linked = linked;
    public readonly List<MaterialStockEntry> Stock = stock;
    public readonly int Credit = credit;
}

[Serializable, NetSerializable]
public sealed class MaterialDispenserBuyMessage(ProtoId<MaterialPrototype> material, int sheets) : BoundUserInterfaceMessage
{
    public readonly ProtoId<MaterialPrototype> Material = material;
    public readonly int Sheets = sheets;
}
