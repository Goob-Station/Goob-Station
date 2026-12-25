using System.Linq;
using Content.Goobstation.Server.Economy;
using Content.Goobstation.Server.Visuals;
using Content.Goobstation.Shared.Economy;
using Content.Goobstation.Shared.Security.Tickets;
using Content.Server.Administration.Logs;
using Content.Server.CriminalRecords.Systems;
using Content.Server.Popups;
using Content.Server.Radio.EntitySystems;
using Content.Server.Station.Systems;
using Content.Server.StationRecords.Systems;
using Content.Shared.Access.Systems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.CriminalRecords;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Paper;
using Content.Shared.Security;
using Content.Shared.StationRecords;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Security.Tickets;

public sealed partial class TicketSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private CriminalRecordsSystem _criminalRecords = default!;
    [Dependency] private EconomyPaymentSystem _payment = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private PayrollSystem _payroll = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private TimedVisualsSystem _timedVisuals = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const string SecurityDepartment = "Security";
    private const string SecurityChannel = "Security";

    private static readonly SecurityStatus[] WantableStatuses =
    {
        SecurityStatus.None,
        SecurityStatus.Suspected,
        SecurityStatus.Paroled,
        SecurityStatus.Discharged,
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TicketPrinterComponent, BoundUIOpenedEvent>(OnPrinterOpened);
        SubscribeLocalEvent<TicketPrinterComponent, TicketPrinterRefreshMessage>(OnPrinterRefresh);
        SubscribeLocalEvent<TicketPrinterComponent, TicketPrinterIssueMessage>(OnIssue);

        SubscribeLocalEvent<TicketConsoleComponent, BeforeActivatableUIOpenEvent>(OnConsoleOpen);
        SubscribeLocalEvent<TicketConsoleComponent, EntInsertedIntoContainerMessage>(OnConsoleSlotChanged);
        SubscribeLocalEvent<TicketConsoleComponent, EntRemovedFromContainerMessage>(OnConsoleSlotChanged);
        SubscribeLocalEvent<TicketConsoleComponent, CashCreditChangedEvent>(OnCreditChanged);
        SubscribeLocalEvent<TicketConsoleComponent, TicketConsolePayMessage>(OnPay);
        SubscribeLocalEvent<TicketConsoleComponent, TicketConsoleSetFineMessage>(OnSetFine);
        SubscribeLocalEvent<TicketConsoleComponent, TicketConsoleCancelMessage>(OnCancel);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<StationTicketsComponent>();
        while (query.MoveNext(out var uid, out var tickets))
        {
            if (_timing.CurTime < tickets.NextCheck)
                continue;

            tickets.NextCheck = _timing.CurTime + TimeSpan.FromSeconds(1);

            var changed = false;
            foreach (var ticket in tickets.Tickets.Values)
            {
                if (ticket.Status != TicketStatus.Active || _timing.CurTime < ticket.Deadline)
                    continue;

                ticket.Status = TicketStatus.Overdue;
                OnOverdue(uid, ticket);
                changed = true;
            }

            if (changed)
                UpdateConsoles(uid);
        }
    }

    public int GetFine(Entity<StationTicketsComponent> station, ProtoId<TicketableCrimePrototype> crime)
    {
        if (station.Comp.Fines.TryGetValue(crime, out var fine))
            return fine;

        return _proto.TryIndex(crime, out var proto) ? proto.Fine : 0;
    }

    private List<TicketCrimeEntry> GetCrimes(Entity<StationTicketsComponent> station)
    {
        return _proto.EnumeratePrototypes<TicketableCrimePrototype>()
            .OrderBy(p => p.Tier)
            .ThenBy(p => p.Code)
            .Select(p => new TicketCrimeEntry(p.ID, GetFine(station, p.ID)))
            .ToList();
    }

    private bool TryGetTickets(EntityUid entity, out Entity<StationTicketsComponent> station)
    {
        station = default;
        if (_station.GetOwningStation(entity) is not { } uid)
            return false;

        station = (uid, EnsureComp<StationTicketsComponent>(uid));
        return true;
    }

    private void OnPrinterOpened(Entity<TicketPrinterComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdatePrinterUi(ent, args.Actor);
    }

    private void OnPrinterRefresh(Entity<TicketPrinterComponent> ent, ref TicketPrinterRefreshMessage args)
    {
        UpdatePrinterUi(ent, args.Actor);
    }

    private void UpdatePrinterUi(Entity<TicketPrinterComponent> ent, EntityUid actor)
    {
        var targets = new List<TicketTargetEntry>();
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(_transform.GetMapCoordinates(actor), ent.Comp.Range))
        {
            if (target.Owner == actor)
                continue;

            targets.Add(new TicketTargetEntry(GetNetEntity(target), Identity.Name(target, EntityManager)));
        }

        targets.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));

        var crimes = TryGetTickets(ent, out var station) ? GetCrimes(station) : new List<TicketCrimeEntry>();
        _ui.SetUiState(ent.Owner, TicketPrinterUiKey.Key, new TicketPrinterBuiState(targets, crimes));
    }

    private void OnIssue(Entity<TicketPrinterComponent> ent, ref TicketPrinterIssueMessage args)
    {
        var actor = args.Actor;
        if (_timing.CurTime < ent.Comp.NextPrint
            || !TryGetEntity(args.Target, out var target)
            || !HasComp<HumanoidAppearanceComponent>(target)
            || !_proto.TryIndex(args.Crime, out var crime)
            || !TryGetTickets(ent, out var station))
            return;

        if (!_transform.InRange(Transform(actor).Coordinates, Transform(target.Value).Coordinates, ent.Comp.Range + 0.5f))
        {
            _popup.PopupEntity(Loc.GetString("ticket-printer-out-of-range"), ent, actor);
            UpdatePrinterUi(ent, actor);
            return;
        }

        ent.Comp.NextPrint = _timing.CurTime + ent.Comp.Cooldown;

        var name = Identity.Name(target.Value, EntityManager);
        var issuer = Identity.Name(actor, EntityManager);
        var crimeName = Loc.GetString(crime.Name);
        var ticket = new SecurityTicket
        {
            Number = station.Comp.NextNumber++,
            Name = name,
            Crime = crime.ID,
            Fine = GetFine(station, crime.ID),
            Issuer = issuer,
            Deadline = _timing.CurTime + station.Comp.PayWindow,
        };
        station.Comp.Tickets[ticket.Number] = ticket;

        var item = Spawn(ent.Comp.TicketPrototype, Transform(actor).Coordinates);
        var ticketComp = EnsureComp<TicketComponent>(item);
        ticketComp.Number = ticket.Number;
        ticketComp.Station = station;
        _metaData.SetEntityName(item, Loc.GetString("ticket-item-name", ("number", ticket.Number)));
        if (TryComp<PaperComponent>(item, out var paper))
        {
            _paper.SetContent((item, paper), Loc.GetString("ticket-paper-content",
                ("number", ticket.Number),
                ("name", name),
                ("crime", crimeName),
                ("code", crime.Code),
                ("fine", ticket.Fine),
                ("minutes", (int) station.Comp.PayWindow.TotalMinutes),
                ("issuer", issuer)));
        }

        _hands.PickupOrDrop(actor, item);
        _audio.PlayPvs(ent.Comp.PrintSound, ent);
        _timedVisuals.Activate(ent.Owner);

        AddHistory(station, name, Loc.GetString("ticket-history-issued", ("number", ticket.Number), ("crime", crimeName), ("fine", ticket.Fine)), issuer);
        _radio.SendRadioMessage(ent, Loc.GetString("ticket-issued-announcement",
            ("number", ticket.Number),
            ("name", name),
            ("crime", crimeName),
            ("fine", ticket.Fine),
            ("issuer", issuer)), SecurityChannel, ent);

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(actor):actor} issued ticket #{ticket.Number} to {ToPrettyString(target.Value):target} for {crime.ID} ({ticket.Fine} spesos)");

        UpdateConsoles(station);
    }

    private void AddHistory(EntityUid station, string name, string line, string? initiator)
    {
        if (_records.GetRecordByName(station, name) is not { } id)
            return;

        _criminalRecords.TryAddHistory(new StationRecordKey(id, station), line, initiator);
    }

    private void OnOverdue(EntityUid station, SecurityTicket ticket)
    {
        var crimeName = _proto.TryIndex(ticket.Crime, out var crime) ? Loc.GetString(crime.Name) : ticket.Crime.Id;
        var reason = Loc.GetString("ticket-wanted-reason", ("number", ticket.Number), ("crime", crimeName));

        if (_records.GetRecordByName(station, ticket.Name) is { } id)
        {
            var key = new StationRecordKey(id, station);
            _criminalRecords.TryAddHistory(key, Loc.GetString("ticket-history-overdue", ("number", ticket.Number)), null);

            if (_records.TryGetRecord<CriminalRecord>(key, out var record) && WantableStatuses.Contains(record.Status))
                _criminalRecords.OverwriteStatus(key, record, SecurityStatus.Wanted, reason, Loc.GetString("ticket-system-initiator"));
        }

        var message = Loc.GetString("ticket-overdue-announcement", ("name", ticket.Name), ("number", ticket.Number));
        var query = EntityQueryEnumerator<TicketConsoleComponent>();
        while (query.MoveNext(out var console, out _))
        {
            if (_station.GetOwningStation(console) != station)
                continue;

            _radio.SendRadioMessage(console, message, SecurityChannel, console);
            break;
        }
    }

    private void OnConsoleOpen(Entity<TicketConsoleComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateConsoleUi(ent);
    }

    private void OnConsoleSlotChanged(Entity<TicketConsoleComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdateConsoleUi(ent);
    }

    private void OnConsoleSlotChanged(Entity<TicketConsoleComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        UpdateConsoleUi(ent);
    }

    private void OnCreditChanged(Entity<TicketConsoleComponent> ent, ref CashCreditChangedEvent args)
    {
        UpdateConsoleUi(ent);
    }

    private bool TryGetInsertedTicket(Entity<TicketConsoleComponent> ent, out EntityUid item, out SecurityTicket? ticket, out Entity<StationTicketsComponent> station)
    {
        ticket = null;
        station = default;
        item = EntityUid.Invalid;

        if (_itemSlots.GetItemOrNull(ent, ent.Comp.TicketSlotId) is not { } inserted
            || !TryComp<TicketComponent>(inserted, out var ticketComp)
            || !TryComp<StationTicketsComponent>(ticketComp.Station, out var tickets))
            return false;

        item = inserted;
        station = (ticketComp.Station.Value, tickets);
        return tickets.Tickets.TryGetValue(ticketComp.Number, out ticket);
    }

    private void OnPay(Entity<TicketConsoleComponent> ent, ref TicketConsolePayMessage args)
    {
        if (!TryGetInsertedTicket(ent, out var item, out var ticket, out var station) || ticket == null)
            return;

        if (ticket.Status != TicketStatus.Active)
        {
            _popup.PopupEntity(Loc.GetString("ticket-console-not-payable"), ent, args.Actor);
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            return;
        }

        var card = _itemSlots.GetItemOrNull(ent, ent.Comp.IdSlotId);
        if (!_payment.TryPay(ent, args.Actor, ticket.Fine, Loc.GetString("bank-transaction-ticket", ("number", ticket.Number)), card))
        {
            _audio.PlayPvs(ent.Comp.DenySound, ent);
            return;
        }

        ticket.Status = TicketStatus.Paid;
        QueueDel(item);
        _audio.PlayPvs(ent.Comp.PaidSound, ent);
        _popup.PopupEntity(Loc.GetString("ticket-console-paid", ("number", ticket.Number)), ent, args.Actor);

        AddHistory(station, ticket.Name, Loc.GetString("ticket-history-paid", ("number", ticket.Number)), null);
        Distribute(station, ent, ticket);

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):actor} paid ticket #{ticket.Number} ({ticket.Fine} spesos) for {ticket.Name}");

        UpdateConsoles(station);
    }

    private void Distribute(EntityUid station, EntityUid console, SecurityTicket ticket)
    {
        if (!TryComp<StationEconomyComponent>(station, out var economy))
        {
            _payment.DepositToTreasury(console, ticket.Fine);
            return;
        }

        var recipients = economy.Accounts.Values
            .Where(a => a.Department == SecurityDepartment && _payroll.IsPayable(a))
            .ToList();

        if (recipients.Count == 0)
        {
            _payment.DepositToTreasury(console, ticket.Fine);
            return;
        }

        var share = ticket.Fine / recipients.Count;
        var description = Loc.GetString("bank-transaction-ticket-share", ("number", ticket.Number));
        foreach (var account in recipients)
        {
            if (share <= 0)
                break;

            _bank.ChangeBalance((station, economy), account, share, description);
            _payroll.NotifyAccount(account, Loc.GetString("ticket-share-notification-header"), Loc.GetString("ticket-share-notification-body", ("amount", share), ("number", ticket.Number)));
        }

        _payment.DepositToTreasury(console, ticket.Fine - share * recipients.Count);
    }

    private bool CheckCommandAccess(Entity<TicketConsoleComponent> ent, EntityUid actor)
    {
        var tags = _access.FindAccessTags(actor);
        if (ent.Comp.FineEditAccess.Any(tags.Contains))
            return true;

        _popup.PopupEntity(Loc.GetString("ticket-console-command-denied"), ent, actor);
        _audio.PlayPvs(ent.Comp.DenySound, ent);
        return false;
    }

    private void OnCancel(Entity<TicketConsoleComponent> ent, ref TicketConsoleCancelMessage args)
    {
        if (!TryGetTickets(ent, out var station)
            || !station.Comp.Tickets.TryGetValue(args.Number, out var ticket)
            || ticket.Status != TicketStatus.Active
            || !CheckCommandAccess(ent, args.Actor))
            return;

        ticket.Status = TicketStatus.Cancelled;
        var canceller = Identity.Name(args.Actor, EntityManager);
        AddHistory(station, ticket.Name, Loc.GetString("ticket-history-cancelled", ("number", ticket.Number)), canceller);
        _radio.SendRadioMessage(ent, Loc.GetString("ticket-cancelled-announcement", ("number", ticket.Number), ("name", ticket.Name), ("canceller", canceller)), SecurityChannel, ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):actor} cancelled ticket #{ticket.Number} for {ticket.Name}");
        UpdateConsoles(station);
    }

    private void OnSetFine(Entity<TicketConsoleComponent> ent, ref TicketConsoleSetFineMessage args)
    {
        if (!_proto.HasIndex(args.Crime) || !TryGetTickets(ent, out var station) || !CheckCommandAccess(ent, args.Actor))
            return;

        var fine = Math.Clamp(args.Fine, 0, ent.Comp.MaxFine);
        station.Comp.Fines[args.Crime] = fine;
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):actor} set the ticket fine for {args.Crime} to {fine}");
        UpdateConsoles(station);
    }

    private void UpdateConsoles(EntityUid station)
    {
        var query = EntityQueryEnumerator<TicketConsoleComponent>();
        while (query.MoveNext(out var uid, out var console))
        {
            if (_station.GetOwningStation(uid) == station && _ui.IsUiOpen(uid, TicketConsoleUiKey.Key))
                UpdateConsoleUi((uid, console));
        }
    }

    private void UpdateConsoleUi(Entity<TicketConsoleComponent> ent)
    {
        if (!TryGetTickets(ent, out var station))
            return;

        TicketEntry? inserted = null;
        if (TryGetInsertedTicket(ent, out _, out var ticket, out _) && ticket != null)
            inserted = ToEntry(ticket);

        string? cardName = null;
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.IdSlotId) is { } card)
            cardName = _bank.TryGetAccount(card, out var account) ? account.OwnerName : Name(card);

        var active = station.Comp.Tickets.Values
            .Where(t => t.Status == TicketStatus.Active)
            .OrderBy(t => t.Deadline)
            .Select(ToEntry)
            .ToList();

        var credit = CompOrNull<CashCreditComponent>(ent)?.Credit ?? 0;
        _ui.SetUiState(ent.Owner, TicketConsoleUiKey.Key, new TicketConsoleBuiState(inserted, cardName, credit, active, GetCrimes(station)));
    }

    private static TicketEntry ToEntry(SecurityTicket ticket)
    {
        return new TicketEntry(ticket.Number, ticket.Name, ticket.Crime, ticket.Fine, ticket.Deadline, ticket.Status);
    }
}
