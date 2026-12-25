using System.Diagnostics.CodeAnalysis;
using Content.Goobstation.Shared.Economy;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Content.Server.Administration.Logs;
using Content.Server.StationRecords.Systems;
using Content.Shared.StationRecords;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Economy;

public sealed partial class BankSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedJobSystem _job = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<BankCardComponent, ComponentShutdown>(OnCardShutdown);
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        if (args.JobId == null
            || !TryComp<StationEconomyComponent>(args.Station, out var economy)
            || !_idCard.TryFindIdCard(args.Mob, out var card))
            return;

        var profile = _proto.Index(economy.Profile);
        ProtoId<JobPrototype> job = args.JobId;

        var account = CreateAccount((args.Station, economy),
            card.Comp.FullName ?? Name(args.Mob),
            card.Comp.LocalizedJobTitle ?? string.Empty,
            job,
            GetPayrollDepartment(profile, job),
            profile.JobStartingBalances.GetValueOrDefault(job, profile.StartingBalance));

        account.JobWeight = profile.JobWeights.GetValueOrDefault(job, profile.DefaultWeight);
        if (_mind.TryGetMind(args.Player.UserId, out var mind, out _))
            account.Mind = mind;

        LinkCard((args.Station, economy), account, card);
    }

    private void OnCardShutdown(Entity<BankCardComponent> ent, ref ComponentShutdown args)
    {
        if (TryGetAccount(ent.AsNullable(), out var account) && account.Card == ent.Owner)
            account.Card = null;
    }

    public ProtoId<DepartmentPrototype>? GetPayrollDepartment(PayrollProfilePrototype profile, ProtoId<JobPrototype> job)
    {
        if (profile.JobDepartments.TryGetValue(job, out var overridden))
            return overridden;

        if (_job.TryGetPrimaryDepartment(job, out var primary))
            return primary.ID;

        if (_job.TryGetDepartment(job, out var department))
            return department.ID;

        return null;
    }

    public BankAccount CreateAccount(
        Entity<StationEconomyComponent> station,
        string ownerName,
        string jobTitle,
        ProtoId<JobPrototype>? job,
        ProtoId<DepartmentPrototype>? department,
        int startingBalance)
    {
        int number;
        do
        {
            number = _random.Next(100000, 1000000);
        }
        while (station.Comp.Accounts.ContainsKey(number));

        var account = new BankAccount
        {
            Number = number,
            OwnerName = ownerName,
            JobTitle = jobTitle,
            Job = job,
            Department = department,
            Balance = startingBalance,
        };

        station.Comp.Accounts[number] = account;
        AddHistory(station, account, startingBalance, Loc.GetString("bank-transaction-opening"));
        return account;
    }

    public void LinkCard(Entity<StationEconomyComponent> station, BankAccount account, EntityUid card)
    {
        if (account.Card is { } oldCard && oldCard != card && TryComp<BankCardComponent>(oldCard, out var oldBank))
        {
            oldBank.AccountNumber = null;
            oldBank.Station = null;
        }

        var bank = EnsureComp<BankCardComponent>(card);

        if (bank.AccountNumber is { } previous
            && previous != account.Number
            && bank.Station is { } previousStation
            && TryComp<StationEconomyComponent>(previousStation, out var previousEconomy)
            && previousEconomy.Accounts.TryGetValue(previous, out var previousAccount)
            && previousAccount.Card == card)
        {
            previousAccount.Card = null;
        }

        bank.AccountNumber = account.Number;
        bank.Station = station;
        account.Card = card;
        SyncFromCard(station, account);
    }

    public bool CanLinkCard(BankAccount account, EntityUid card)
    {
        if (account.Card == card || !HasComp<IdCardComponent>(card))
            return false;

        return !TryGetAccount(card, out var existing) || existing == account;
    }

    public void UnlinkCard(BankAccount account)
    {
        if (account.Card is { } card && TryComp<BankCardComponent>(card, out var bank) && bank.AccountNumber == account.Number)
        {
            bank.AccountNumber = null;
            bank.Station = null;
        }

        account.Card = null;
    }

    public void SyncFromCard(Entity<StationEconomyComponent> station, BankAccount account)
    {
        if (account.Card is not { } card || !TryComp<IdCardComponent>(card, out var id))
            return;

        var name = string.IsNullOrWhiteSpace(id.FullName) ? account.OwnerName : id.FullName;
        var title = id.LocalizedJobTitle ?? string.Empty;
        var job = GetCardJob((card, id)) ?? account.Job;

        if (name == account.OwnerName && title == account.JobTitle && job == account.Job)
            return;

        account.OwnerName = name;
        account.JobTitle = title;

        if (job is { } newJob && newJob != account.Job)
        {
            var profile = _proto.Index(station.Comp.Profile);
            account.Job = newJob;
            account.Department = GetPayrollDepartment(profile, newJob);
            account.JobWeight = profile.JobWeights.GetValueOrDefault(newJob, profile.DefaultWeight);
        }

        var ev = new BankAccountChangedEvent(station, account);
        RaiseLocalEvent(ref ev);
    }

    private ProtoId<JobPrototype>? GetCardJob(Entity<IdCardComponent> card)
    {
        if (TryComp<StationRecordKeyStorageComponent>(card, out var storage)
            && storage.Key is { } key
            && _records.TryGetRecord<GeneralStationRecord>(key, out var record)
            && _proto.HasIndex<JobPrototype>(record.JobPrototype))
            return record.JobPrototype;

        return card.Comp.JobPrototype;
    }

    public bool TryGetAccount(Entity<BankCardComponent?> card, [NotNullWhen(true)] out BankAccount? account)
    {
        account = null;
        if (!Resolve(card, ref card.Comp, false)
            || card.Comp.AccountNumber is not { } number
            || !TryComp<StationEconomyComponent>(card.Comp.Station, out var economy)
            || !economy.Accounts.TryGetValue(number, out account))
            return false;

        if (account.Card == card.Owner)
            return true;

        account = null;
        return false;
    }

    public bool TryGetAccount(EntityUid card, [NotNullWhen(true)] out BankAccount? account, [NotNullWhen(true)] out Entity<StationEconomyComponent>? station)
    {
        station = null;
        if (!TryGetAccount(card, out account)
            || !TryComp<BankCardComponent>(card, out var bank)
            || !TryComp<StationEconomyComponent>(bank.Station, out var economy))
            return false;

        station = (bank.Station.Value, economy);
        return true;
    }

    public bool TryGetUserAccount(EntityUid user, [NotNullWhen(true)] out BankAccount? account, [NotNullWhen(true)] out Entity<StationEconomyComponent>? station, out EntityUid card)
    {
        account = null;
        station = null;
        card = EntityUid.Invalid;

        if (!_idCard.TryFindIdCard(user, out var id))
            return false;

        card = id;
        return TryGetAccount(id, out account, out station);
    }

    public bool TryGetAccount(Entity<StationEconomyComponent> station, int number, [NotNullWhen(true)] out BankAccount? account)
    {
        return station.Comp.Accounts.TryGetValue(number, out account);
    }

    public bool TryFindAccount(int number, [NotNullWhen(true)] out BankAccount? account, [NotNullWhen(true)] out Entity<StationEconomyComponent>? station)
    {
        var query = EntityQueryEnumerator<StationEconomyComponent>();
        while (query.MoveNext(out var uid, out var economy))
        {
            if (!economy.Accounts.TryGetValue(number, out account))
                continue;

            station = (uid, economy);
            return true;
        }

        account = null;
        station = null;
        return false;
    }

    public void ChangeBalance(Entity<StationEconomyComponent> station, BankAccount account, int amount, string description)
    {
        account.Balance += amount;
        AddHistory(station, account, amount, description);
    }

    public bool TryWithdraw(Entity<StationEconomyComponent> station, BankAccount account, int amount, string description)
    {
        if (amount <= 0 || account.Balance < amount)
            return false;

        ChangeBalance(station, account, -amount, description);
        return true;
    }

    private void AddHistory(Entity<StationEconomyComponent> station, BankAccount account, int amount, string description)
    {
        account.History.Add(new BankTransaction(_timing.CurTime, amount, description));
        if (account.History.Count > station.Comp.HistoryLimit)
            account.History.RemoveRange(0, account.History.Count - station.Comp.HistoryLimit);

        var ev = new BankAccountChangedEvent(station, account);
        RaiseLocalEvent(ref ev);
    }
}

[ByRefEvent]
public readonly record struct BankAccountChangedEvent(Entity<StationEconomyComponent> Station, BankAccount Account);
