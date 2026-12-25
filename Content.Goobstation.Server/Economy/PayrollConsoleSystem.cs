using Content.Goobstation.Shared.Economy;
using Content.Server.Popups;
using Content.Server.Station.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.Roles;
using Content.Shared.UserInterface;
using Content.Server.Administration.Logs;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.Economy;

public sealed partial class PayrollConsoleSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private PayrollSystem _payroll = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private readonly HashSet<EntityUid> _dirtyStations = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PayrollConsoleComponent, BeforeActivatableUIOpenEvent>(OnBeforeUiOpen);
        SubscribeLocalEvent<PayrollConsoleComponent, EntInsertedIntoContainerMessage>(OnCardInserted);
        SubscribeLocalEvent<PayrollConsoleComponent, EntRemovedFromContainerMessage>(OnCardRemoved);

        Subs.BuiEvents<PayrollConsoleComponent>(PayrollConsoleUiKey.Key, subs =>
        {
            subs.Event<PayrollSetWageMessage>(OnSetWage);
            subs.Event<PayrollSetMultiplierMessage>(OnSetMultiplier);
            subs.Event<PayrollBonusMessage>(OnBonus);
            subs.Event<PayrollLinkCardMessage>(OnLinkCard);
            subs.Event<PayrollUnlinkCardMessage>(OnUnlinkCard);
        });

        SubscribeLocalEvent<StationEconomyComponent, BankBalanceUpdatedEvent>(OnTreasuryChanged);
        SubscribeLocalEvent<BankAccountChangedEvent>(OnAccountChanged);
        SubscribeLocalEvent<PayrollProjectionChangedEvent>(OnProjectionChanged);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_dirtyStations.Count == 0)
            return;

        var query = EntityQueryEnumerator<PayrollConsoleComponent>();
        while (query.MoveNext(out var uid, out var console))
        {
            if (_station.GetOwningStation(uid) is { } station
                && _dirtyStations.Contains(station)
                && _ui.IsUiOpen(uid, PayrollConsoleUiKey.Key))
                UpdateUi((uid, console));
        }

        _dirtyStations.Clear();
    }

    private void OnBeforeUiOpen(Entity<PayrollConsoleComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateUi(ent);
    }

    private void OnCardInserted(Entity<PayrollConsoleComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.CardSlotId)
            UpdateUi(ent);
    }

    private void OnCardRemoved(Entity<PayrollConsoleComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.CardSlotId)
            UpdateUi(ent);
    }

    private void OnTreasuryChanged(Entity<StationEconomyComponent> ent, ref BankBalanceUpdatedEvent args)
    {
        _dirtyStations.Add(ent);
    }

    private void OnAccountChanged(ref BankAccountChangedEvent args)
    {
        _dirtyStations.Add(args.Station);
    }

    private void OnProjectionChanged(ref PayrollProjectionChangedEvent args)
    {
        _dirtyStations.Add(args.Station);
    }

    private bool TryGetEconomy(EntityUid console, EntityUid actor, out Entity<StationEconomyComponent> station)
    {
        station = default;
        if (_station.GetOwningStation(console) is not { } uid || !TryComp<StationEconomyComponent>(uid, out var economy))
            return false;

        station = (uid, economy);
        if (_access.IsAllowed(actor, console))
            return true;

        _popup.PopupEntity(Loc.GetString("payroll-console-access-denied"), console, actor);
        return false;
    }

    private void OnSetWage(Entity<PayrollConsoleComponent> ent, ref PayrollSetWageMessage args)
    {
        if (!TryGetEconomy(ent, args.Actor, out var station) || !station.Comp.DepartmentWages.ContainsKey(args.Department))
            return;

        _payroll.SetWage(station, args.Department, args.Wage);
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):actor} set {args.Department} payroll wage to {station.Comp.DepartmentWages[args.Department]}");
        _dirtyStations.Add(station);
    }

    private void OnSetMultiplier(Entity<PayrollConsoleComponent> ent, ref PayrollSetMultiplierMessage args)
    {
        if (!TryGetEconomy(ent, args.Actor, out var station) || !_bank.TryGetAccount(station, args.AccountNumber, out var account))
            return;

        if (_bank.TryGetUserAccount(args.Actor, out var own, out _, out _) && own == account)
        {
            _popup.PopupEntity(Loc.GetString("payroll-console-multiplier-self"), ent, args.Actor);
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            _dirtyStations.Add(station);
            return;
        }

        _payroll.SetMultiplier(station, account, args.Multiplier);
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):actor} set pay multiplier of {account.OwnerName} ({account.Number}) to {account.PayMultiplier:P0}");
        _dirtyStations.Add(station);
    }

    private void OnBonus(Entity<PayrollConsoleComponent> ent, ref PayrollBonusMessage args)
    {
        if (!TryGetEconomy(ent, args.Actor, out var station) || !_bank.TryGetAccount(station, args.AccountNumber, out var account))
            return;

        if (_bank.TryGetUserAccount(args.Actor, out var own, out _, out _) && own == account)
        {
            _popup.PopupEntity(Loc.GetString("payroll-console-bonus-self"), ent, args.Actor);
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            return;
        }

        var reason = args.Reason.Length > 64 ? args.Reason[..64] : args.Reason;
        if (!_payroll.TryPayBonus(station, account, args.Amount, reason))
        {
            _popup.PopupEntity(Loc.GetString("payroll-console-bonus-failed"), ent, args.Actor);
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            return;
        }

        _audio.PlayPvs(ent.Comp.ConfirmSound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(args.Actor):actor} paid a {args.Amount} spesos bonus to {account.OwnerName} ({account.Number}). Reason: {reason}");
    }

    private void OnLinkCard(Entity<PayrollConsoleComponent> ent, ref PayrollLinkCardMessage args)
    {
        if (!TryGetEconomy(ent, args.Actor, out var station)
            || !_bank.TryGetAccount(station, args.AccountNumber, out var account)
            || _itemSlots.GetItemOrNull(ent, ent.Comp.CardSlotId) is not { } card)
            return;

        if (!_bank.CanLinkCard(account, card))
        {
            _popup.PopupEntity(Loc.GetString("payroll-console-link-taken"), ent, args.Actor);
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            return;
        }

        _bank.LinkCard(station, account, card);
        _audio.PlayPvs(ent.Comp.ConfirmSound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(args.Actor):actor} linked account {account.Number} ({account.OwnerName}) to {ToPrettyString(card):card}");
        _dirtyStations.Add(station);
    }

    private void OnUnlinkCard(Entity<PayrollConsoleComponent> ent, ref PayrollUnlinkCardMessage args)
    {
        if (!TryGetEconomy(ent, args.Actor, out var station)
            || !_bank.TryGetAccount(station, args.AccountNumber, out var account)
            || account.Card is not { } card)
            return;

        _bank.UnlinkCard(account);
        _audio.PlayPvs(ent.Comp.ConfirmSound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(args.Actor):actor} unlinked account {account.Number} ({account.OwnerName}) from {ToPrettyString(card):card}");
        _dirtyStations.Add(station);
    }

    private void UpdateUi(Entity<PayrollConsoleComponent> ent)
    {
        if (_station.GetOwningStation(ent) is not { } uid || !TryComp<StationEconomyComponent>(uid, out var economy))
            return;

        Entity<StationEconomyComponent> station = (uid, economy);
        var profile = _proto.Index(economy.Profile);
        var projected = _payroll.GetProjectedPay(station);
        var card = _itemSlots.GetItemOrNull(ent, ent.Comp.CardSlotId);

        var counts = new Dictionary<ProtoId<DepartmentPrototype>, int>();
        var costs = new Dictionary<ProtoId<DepartmentPrototype>, int>();
        foreach (var (number, pay) in projected)
        {
            if (!economy.Accounts.TryGetValue(number, out var payable) || payable.Department is not { } payableDepartment)
                continue;

            counts[payableDepartment] = counts.GetValueOrDefault(payableDepartment) + 1;
            costs[payableDepartment] = costs.GetValueOrDefault(payableDepartment) + pay;
        }

        var departments = new List<PayrollDepartmentEntry>();
        foreach (var (department, wage) in economy.DepartmentWages)
        {
            departments.Add(new PayrollDepartmentEntry(department, wage, counts.GetValueOrDefault(department), costs.GetValueOrDefault(department)));
        }

        var employees = new List<PayrollEmployeeEntry>();
        foreach (var account in economy.Accounts.Values)
        {
            employees.Add(new PayrollEmployeeEntry(account.Number,
                account.OwnerName,
                account.JobTitle,
                account.Department,
                account.PayMultiplier,
                projected.GetValueOrDefault(account.Number),
                account.LastPaycheck,
                projected.ContainsKey(account.Number),
                card is { } linkCard && _bank.CanLinkCard(account, linkCard),
                account.Card != null));
        }

        string? cardName = null;
        int? cardAccount = null;
        if (card is { } inserted)
        {
            cardName = TryComp<IdCardComponent>(inserted, out var id) && id.FullName is { } fullName ? fullName : Name(inserted);
            if (_bank.TryGetAccount(inserted, out var linked))
                cardAccount = linked.Number;
        }

        var state = new PayrollConsoleBuiState(_payroll.GetTreasury(station),
            economy.Reserve,
            economy.NextPayday,
            economy.PayModifier,
            profile.MaxWage,
            profile.MaxPayMultiplier,
            profile.MaxBonus,
            departments,
            employees,
            cardName,
            cardAccount);

        _ui.SetUiState(ent.Owner, PayrollConsoleUiKey.Key, state);
    }
}
