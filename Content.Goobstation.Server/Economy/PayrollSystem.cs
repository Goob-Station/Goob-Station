using Content.Goobstation.Common.Economy;
using Content.Goobstation.Shared.Economy;
using Content.Server.Cargo.Systems;
using Content.Server.CartridgeLoader;
using Content.Server.Chat.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.CartridgeLoader;
using Content.Shared.Database;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Roles;
using Content.Server.Administration.Logs;
using Robust.Server.Player;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Economy;

public sealed partial class PayrollSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StationEconomyComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<StationEconomyComponent, TreasuryReserveEvent>(OnTreasuryReserve);
    }

    private void OnMapInit(Entity<StationEconomyComponent> ent, ref MapInitEvent args)
    {
        var profile = _proto.Index(ent.Comp.Profile);
        foreach (var (department, wage) in profile.DepartmentWages)
        {
            ent.Comp.DepartmentWages.TryAdd(department, wage);
        }

        ent.Comp.NextPayday = _timing.CurTime + ent.Comp.PayInterval;
    }

    private void OnTreasuryReserve(Entity<StationEconomyComponent> ent, ref TreasuryReserveEvent args)
    {
        if (args.Account != ent.Comp.TreasuryAccount.Id)
            return;

        args.Reserve += ent.Comp.Reserve;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<StationEconomyComponent>();
        while (query.MoveNext(out var uid, out var economy))
        {
            if (_timing.CurTime >= economy.NextPayday)
            {
                economy.NextPayday = _timing.CurTime + economy.PayInterval;
                RunPayroll((uid, economy));
            }

            if (_timing.CurTime < economy.NextRefresh)
                continue;

            economy.NextRefresh = _timing.CurTime + economy.RefreshInterval;
            Refresh((uid, economy));
        }
    }

    public void Refresh(Entity<StationEconomyComponent> station)
    {
        foreach (var account in station.Comp.Accounts.Values)
        {
            _bank.SyncFromCard(station, account);
        }

        var projected = GetProjectedPay(station);
        var reserve = 0;
        var hash = new HashCode();
        foreach (var (number, pay) in projected)
        {
            reserve += pay;
            hash.Add(number);
            hash.Add(pay);
        }

        if (station.Comp.Reserve != reserve)
        {
            station.Comp.Reserve = reserve;
            Dirty(station);
        }

        var projectionHash = hash.ToHashCode();
        if (projectionHash == station.Comp.ProjectionHash)
            return;

        station.Comp.ProjectionHash = projectionHash;
        var ev = new PayrollProjectionChangedEvent(station);
        RaiseLocalEvent(ref ev);
    }

    public bool IsPayable(BankAccount account)
    {
        if (account.Department == null
            || !TryComp<MindComponent>(account.Mind, out var mind)
            || !_player.TryGetSessionById(mind.UserId, out _)
            || mind.OwnedEntity is not { } body
            || TerminatingOrDeleted(body)
            || !TryComp<MobStateComponent>(body, out var mobState))
            return false;

        return !_mobState.IsDead(body, mobState);
    }

    public Dictionary<int, int> GetProjectedPay(Entity<StationEconomyComponent> station)
    {
        var result = new Dictionary<int, int>();
        foreach (var account in station.Comp.Accounts.Values)
        {
            if (!IsPayable(account))
                continue;

            var wage = station.Comp.DepartmentWages.GetValueOrDefault(account.Department!.Value) * station.Comp.PayModifier;
            result[account.Number] = (int) MathF.Floor(wage * account.JobWeight * account.PayMultiplier);
        }

        return result;
    }

    public int GetTreasury(Entity<StationEconomyComponent> station)
    {
        return _cargo.GetBalanceFromAccount(station.Owner, station.Comp.TreasuryAccount);
    }

    public int GetSpendable(Entity<StationEconomyComponent> station)
    {
        return Math.Max(0, GetTreasury(station) - station.Comp.Reserve);
    }

    public void RunPayroll(Entity<StationEconomyComponent> station)
    {
        if (!TryComp<StationBankAccountComponent>(station, out var bank))
            return;

        foreach (var account in station.Comp.Accounts.Values)
        {
            _bank.SyncFromCard(station, account);
        }

        var projected = GetProjectedPay(station);
        var total = 0;
        foreach (var pay in projected.Values)
        {
            total += pay;
        }

        if (total <= 0)
            return;

        var treasury = _cargo.GetBalanceFromAccount((station.Owner, bank), station.Comp.TreasuryAccount);
        var ratio = treasury >= total ? 1f : Math.Max(0, treasury) / (float) total;

        var paid = 0;
        foreach (var (number, pay) in projected)
        {
            if (!station.Comp.Accounts.TryGetValue(number, out var account))
                continue;

            var amount = (int) MathF.Floor(pay * ratio);
            account.LastPaycheck = amount;
            if (amount <= 0)
                continue;

            paid += amount;
            _bank.ChangeBalance(station, account, amount, Loc.GetString("bank-transaction-payroll"));
            NotifyAccount(account, Loc.GetString("payroll-notification-header"), Loc.GetString("payroll-notification-body", ("amount", amount), ("balance", account.Balance)));
        }

        if (paid > 0)
            _cargo.UpdateBankAccount((station.Owner, bank), -paid, station.Comp.TreasuryAccount);

        _adminLog.Add(LogType.Action, LogImpact.Low, $"Payroll paid {paid} of {total} spesos on {ToPrettyString(station):station}");

        if (ratio < 1f)
        {
            _chat.DispatchStationAnnouncement(station,
                Loc.GetString("payroll-shortfall-announcement", ("percent", (int) MathF.Floor(ratio * 100f))),
                Loc.GetString("payroll-announcement-sender"),
                colorOverride: Color.Gold);
        }

        Refresh(station);
    }

    public void SetWage(Entity<StationEconomyComponent> station, ProtoId<DepartmentPrototype> department, int wage)
    {
        var profile = _proto.Index(station.Comp.Profile);
        station.Comp.DepartmentWages[department] = Math.Clamp(wage, 0, profile.MaxWage);
        Refresh(station);
    }

    public void SetMultiplier(Entity<StationEconomyComponent> station, BankAccount account, float multiplier)
    {
        var profile = _proto.Index(station.Comp.Profile);
        account.PayMultiplier = Math.Clamp(multiplier, 0f, profile.MaxPayMultiplier);
        Refresh(station);
    }

    public bool TryPayBonus(Entity<StationEconomyComponent> station, BankAccount account, int amount, string reason)
    {
        if (amount <= 0
            || amount > _proto.Index(station.Comp.Profile).MaxBonus
            || amount > GetSpendable(station))
            return false;

        _cargo.UpdateBankAccount(station.Owner, -amount, station.Comp.TreasuryAccount);

        var description = string.IsNullOrWhiteSpace(reason)
            ? Loc.GetString("bank-transaction-bonus")
            : Loc.GetString("bank-transaction-bonus-reason", ("reason", reason));
        _bank.ChangeBalance(station, account, amount, description);
        NotifyAccount(account, Loc.GetString("payroll-bonus-notification-header"), description);
        return true;
    }

    public void NotifyAccount(BankAccount account, string header, string message)
    {
        if (account.Card is not { } card
            || !_container.TryGetContainingContainer(card, out var container)
            || !HasComp<CartridgeLoaderComponent>(container.Owner))
            return;

        _cartridgeLoader.SendNotification(container.Owner, header, message);
    }
}

[ByRefEvent]
public readonly record struct PayrollProjectionChangedEvent(Entity<StationEconomyComponent> Station);
