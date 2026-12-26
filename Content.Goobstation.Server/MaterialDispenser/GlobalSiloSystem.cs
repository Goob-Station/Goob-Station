using System.Linq;
using Content.Goobstation.Server.Economy;
using Content.Goobstation.Server.Visuals;
using Content.Goobstation.Shared.Economy;
using Content.Goobstation.Shared.MaterialDispenser;
using Content.Server.Administration.Logs;
using Content.Server.Materials;
using Content.Server.Popups;
using Content.Server.Station.Systems;
using Content.Shared.Access.Systems;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Materials;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.MaterialDispenser;

public sealed partial class GlobalSiloSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private EconomyPaymentSystem _payment = default!;
    [Dependency] private MaterialStorageSystem _materialStorage = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private TimedVisualsSystem _timedVisuals = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const int DefaultSheetVolume = 100;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GlobalSiloComponent, BeforeActivatableUIOpenEvent>(OnSiloOpen);
        SubscribeLocalEvent<GlobalSiloComponent, MaterialAmountChangedEvent>(OnSiloMaterialsChanged);
        SubscribeLocalEvent<GlobalSiloComponent, GlobalSiloSetPriceMessage>(OnSetPrice);
        SubscribeLocalEvent<GlobalSiloComponent, GlobalSiloEjectMessage>(OnEject);

        SubscribeLocalEvent<MaterialDispenserComponent, BeforeActivatableUIOpenEvent>(OnDispenserOpen);
        SubscribeLocalEvent<MaterialDispenserComponent, CashCreditChangedEvent>(OnCreditChanged);
        SubscribeLocalEvent<MaterialDispenserComponent, MaterialDispenserBuyMessage>(OnBuy);
    }

    public int GetSheetVolume(ProtoId<MaterialPrototype> material)
    {
        return TryGetSheetVolume(material, out var volume) ? volume : DefaultSheetVolume;
    }

    private bool TryGetSheetVolume(ProtoId<MaterialPrototype> material, out int volume)
    {
        volume = 0;
        return _proto.TryIndex(material, out var proto)
               && proto.StackEntity is { } stack
               && _proto.TryIndex(stack, out var stackProto)
               && stackProto.TryComp<PhysicalCompositionComponent>(out var composition, _factory)
               && composition.MaterialComposition.TryGetValue(material, out volume)
               && volume > 0;
    }

    public int GetPrice(Entity<GlobalSiloComponent> silo, ProtoId<MaterialPrototype> material)
    {
        if (silo.Comp.Prices.TryGetValue(material, out var price))
            return price;

        if (silo.Comp.BasePrices.TryGetValue(material, out var basePrice))
            return basePrice;

        var value = _proto.TryIndex(material, out var proto) ? proto.Price * GetSheetVolume(material) : 0;
        return Math.Max(1, (int) Math.Round(value / silo.Comp.FallbackPriceDivisor));
    }

    public Entity<GlobalSiloComponent, MaterialStorageComponent>? FindSilo(EntityUid entity)
    {
        var station = _station.GetOwningStation(entity);
        if (station == null)
            return null;

        var query = EntityQueryEnumerator<GlobalSiloComponent, MaterialStorageComponent>();
        while (query.MoveNext(out var uid, out var silo, out var storage))
        {
            if (_station.GetOwningStation(uid) == station)
                return (uid, silo, storage);
        }

        return null;
    }

    private List<MaterialStockEntry> GetStock(Entity<GlobalSiloComponent, MaterialStorageComponent> silo)
    {
        var stock = new List<MaterialStockEntry>();
        foreach (var (material, amount) in silo.Comp2.Storage)
        {
            if (!TryGetSheetVolume(material, out var volume))
                continue;

            var sheets = amount / volume;
            if (sheets <= 0)
                continue;

            stock.Add(new MaterialStockEntry(material, sheets, GetPrice((silo.Owner, silo.Comp1), material)));
        }

        return stock.OrderBy(s => s.Material.Id).ToList();
    }

    private void OnSiloOpen(Entity<GlobalSiloComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateSiloUi(ent);
    }

    private void OnSiloMaterialsChanged(Entity<GlobalSiloComponent> ent, ref MaterialAmountChangedEvent args)
    {
        UpdateAll(ent);
    }

    private void OnSetPrice(Entity<GlobalSiloComponent> ent, ref GlobalSiloSetPriceMessage args)
    {
        if (!_proto.HasIndex(args.Material))
            return;

        var tags = _access.FindAccessTags(args.Actor);
        if (!ent.Comp.PriceEditAccess.Any(tags.Contains))
        {
            _popup.PopupEntity(Loc.GetString("global-silo-price-denied"), ent, args.Actor);
            UpdateSiloUi(ent);
            return;
        }

        var price = Math.Clamp(args.Price, 0, ent.Comp.MaxPrice);
        ent.Comp.Prices[args.Material] = price;
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):actor} set the silo price of {args.Material} to {price}");
        UpdateAll(ent);
    }

    private void OnEject(Entity<GlobalSiloComponent> ent, ref GlobalSiloEjectMessage args)
    {
        if (args.Sheets <= 0 || args.Sheets > ent.Comp.MaxEjectSheets || !_proto.HasIndex(args.Material)
            || !TryComp<MaterialStorageComponent>(ent, out var storage))
            return;

        var tags = _access.FindAccessTags(args.Actor);
        if (!ent.Comp.EjectAccess.Any(tags.Contains))
        {
            _popup.PopupEntity(Loc.GetString("global-silo-eject-denied"), ent, args.Actor);
            return;
        }

        if (!TryGetSheetVolume(args.Material, out var volume))
            return;

        var sheets = Math.Min(args.Sheets, storage.Storage.GetValueOrDefault(args.Material) / volume);
        if (sheets <= 0)
            return;

        var spawned = _materialStorage.EjectMaterial(ent, args.Material, sheets * volume, component: storage);
        if (spawned.Count == 0)
            return;

        _hands.PickupOrDrop(args.Actor, spawned[0]);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):actor} ejected {sheets} sheets of {args.Material} from {ToPrettyString(ent):silo}");
    }

    private void UpdateAll(Entity<GlobalSiloComponent> silo)
    {
        UpdateSiloUi(silo);

        var station = _station.GetOwningStation(silo);
        var query = EntityQueryEnumerator<MaterialDispenserComponent>();
        while (query.MoveNext(out var uid, out var dispenser))
        {
            if (_station.GetOwningStation(uid) == station && _ui.IsUiOpen(uid, MaterialDispenserUiKey.Key))
                UpdateDispenserUi((uid, dispenser));
        }
    }

    private void UpdateSiloUi(Entity<GlobalSiloComponent> ent)
    {
        if (!TryComp<MaterialStorageComponent>(ent, out var storage))
            return;

        _ui.SetUiState(ent.Owner, GlobalSiloUiKey.Key, new GlobalSiloBuiState(GetStock((ent, ent.Comp, storage)), ent.Comp.MaxPrice));
    }

    private void OnDispenserOpen(Entity<MaterialDispenserComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateDispenserUi(ent);
    }

    private void OnCreditChanged(Entity<MaterialDispenserComponent> ent, ref CashCreditChangedEvent args)
    {
        UpdateDispenserUi(ent);
    }

    private void UpdateDispenserUi(Entity<MaterialDispenserComponent> ent)
    {
        var silo = FindSilo(ent);
        var stock = silo is { } found ? GetStock(found) : new List<MaterialStockEntry>();
        var credit = CompOrNull<CashCreditComponent>(ent)?.Credit ?? 0;
        _ui.SetUiState(ent.Owner, MaterialDispenserUiKey.Key, new MaterialDispenserBuiState(silo != null, stock, credit));
    }

    private void OnBuy(Entity<MaterialDispenserComponent> ent, ref MaterialDispenserBuyMessage args)
    {
        if (args.Sheets <= 0 || args.Sheets > ent.Comp.MaxSheets || FindSilo(ent) is not { } silo
            || !TryGetSheetVolume(args.Material, out var volume))
            return;

        var units = volume * args.Sheets;
        if (silo.Comp2.Storage.GetValueOrDefault(args.Material) < units)
        {
            _popup.PopupEntity(Loc.GetString("material-dispenser-out-of-stock"), ent, args.Actor);
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            UpdateDispenserUi(ent);
            return;
        }

        var price = GetPrice((silo.Owner, silo.Comp1), args.Material) * args.Sheets;
        var name = _proto.TryIndex(args.Material, out var material) ? Loc.GetString(material.Name) : args.Material.Id;
        if (!_payment.TryPay(ent, args.Actor, price, Loc.GetString("bank-transaction-materials", ("amount", args.Sheets), ("material", name))))
        {
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            return;
        }

        _materialStorage.TryChangeMaterialAmount(silo.Owner, args.Material, -units, silo.Comp2);
        var spawned = _materialStorage.SpawnMultipleFromMaterial(units, args.Material, Transform(ent).Coordinates);
        if (spawned.Count > 0)
            _hands.PickupOrDrop(args.Actor, spawned[0]);

        _payment.DepositToTreasury(ent, price);
        _audio.PlayPvs(ent.Comp.DispenseSound, ent);
        _timedVisuals.Activate(ent.Owner);
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):actor} bought {args.Sheets} sheets of {args.Material} for {price} spesos at {ToPrettyString(ent):dispenser}");
    }
}
