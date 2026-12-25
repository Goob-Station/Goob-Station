using Content.Goobstation.Shared.Economy;
using Content.Server.Administration.Logs;
using Content.Server.Popups;
using Content.Server.Stack;
using Content.Shared.Access.Systems;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Utility;

namespace Content.Goobstation.Server.Economy;

public sealed partial class PaymentTerminalSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private PayrollSystem _payroll = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private StackSystem _stack = default!;

    private const string CashType = "Credit";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalLinkMessage>(OnLink);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalUnlinkMessage>(OnUnlink);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalChargeMessage>(OnCharge);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalCancelMessage>(OnCancel);
        SubscribeLocalEvent<PaymentTerminalComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<PaymentTerminalComponent, ExaminedEvent>(OnExamined);
    }

    private void OnLink(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalLinkMessage args)
    {
        if (!_bank.TryGetUserAccount(args.Actor, out var account, out _, out _))
        {
            _popup.PopupEntity(Loc.GetString("payment-terminal-no-account"), ent, args.Actor);
            return;
        }

        ent.Comp.OwnerAccount = account.Number;
        ent.Comp.OwnerName = account.OwnerName;
        ClearCharge(ent);
    }

    private void OnUnlink(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalUnlinkMessage args)
    {
        ent.Comp.OwnerAccount = null;
        ent.Comp.OwnerName = null;
        ClearCharge(ent);
    }

    private void OnCharge(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalChargeMessage args)
    {
        if (ent.Comp.OwnerAccount == null || args.Amount <= 0 || args.Amount > ent.Comp.MaxCharge)
            return;

        var memo = args.Memo.Trim();
        ent.Comp.Pending = args.Amount;
        ent.Comp.Memo = memo.Length > ent.Comp.MaxMemoLength ? memo[..ent.Comp.MaxMemoLength] : memo;
        Dirty(ent);
    }

    private void OnCancel(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalCancelMessage args)
    {
        ClearCharge(ent);
    }

    private void ClearCharge(Entity<PaymentTerminalComponent> ent)
    {
        ent.Comp.Pending = 0;
        ent.Comp.Memo = string.Empty;
        Dirty(ent);
    }

    private void OnExamined(Entity<PaymentTerminalComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.OwnerName is not { } owner)
            return;

        args.PushMarkup(ent.Comp.Pending > 0
            ? Loc.GetString("payment-terminal-examine-pending", ("owner", FormattedMessage.EscapeText(owner)), ("amount", ent.Comp.Pending), ("memo", FormattedMessage.EscapeText(ent.Comp.Memo)))
            : Loc.GetString("payment-terminal-examine-idle", ("owner", FormattedMessage.EscapeText(owner))));
    }

    private void OnInteractUsing(Entity<PaymentTerminalComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Pending <= 0 || ent.Comp.OwnerAccount is not { } ownerNumber)
            return;

        if (TryComp<StackComponent>(args.Used, out var stack) && stack.StackTypeId == CashType)
        {
            args.Handled = true;
            PayWithCash(ent, ownerNumber, args.User, (args.Used, stack));
            return;
        }

        if (!_idCard.TryGetIdCard(args.Used, out var card))
            return;

        args.Handled = true;
        PayWithCard(ent, ownerNumber, args.User, card);
    }

    private void PayWithCard(Entity<PaymentTerminalComponent> ent, int ownerNumber, EntityUid user, EntityUid card)
    {
        if (!_bank.TryGetAccount(card, out var payer, out var payerStation)
            || !_bank.TryFindAccount(ownerNumber, out var owner, out var ownerStation))
        {
            Deny(ent, user, Loc.GetString("payment-terminal-no-account"));
            return;
        }

        if (payer == owner)
        {
            Deny(ent, user, Loc.GetString("payment-terminal-self"));
            return;
        }

        var amount = ent.Comp.Pending;
        var memo = ent.Comp.Memo;
        if (!_bank.TryWithdraw(payerStation.Value, payer, amount, Describe("payment-terminal-transaction-out", owner.OwnerName, memo)))
        {
            Deny(ent, user, Loc.GetString("payment-terminal-insufficient", ("amount", amount), ("balance", payer.Balance)));
            return;
        }

        _bank.ChangeBalance(ownerStation.Value, owner, amount, Describe("payment-terminal-transaction-in", payer.OwnerName, memo));
        Complete(ent, user, owner, amount, payer.OwnerName);
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(user):user} paid {amount} spesos from account {payer.Number} to {owner.Number} ({owner.OwnerName}) via {ToPrettyString(ent):terminal}. Memo: {memo}");
    }

    private void PayWithCash(Entity<PaymentTerminalComponent> ent, int ownerNumber, EntityUid user, Entity<StackComponent> cash)
    {
        var amount = ent.Comp.Pending;
        if (cash.Comp.Count < amount)
        {
            Deny(ent, user, Loc.GetString("payment-terminal-not-enough-cash", ("amount", amount)));
            return;
        }

        if (!_bank.TryFindAccount(ownerNumber, out var owner, out var ownerStation))
        {
            Deny(ent, user, Loc.GetString("payment-terminal-no-account"));
            return;
        }

        var change = cash.Comp.Count - amount;
        QueueDel(cash);
        if (change > 0)
            _hands.PickupOrDrop(user, _stack.SpawnAtPosition(change, CashType, Transform(user).Coordinates));

        _bank.ChangeBalance(ownerStation.Value, owner, amount, Describe("payment-terminal-transaction-cash", null, ent.Comp.Memo));
        Complete(ent, user, owner, amount, null);
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(user):user} paid {amount} spesos in cash to {owner.Number} ({owner.OwnerName}) via {ToPrettyString(ent):terminal}");
    }

    private string Describe(string key, string? name, string memo)
    {
        var text = Loc.GetString(key, ("name", name ?? string.Empty));
        return string.IsNullOrWhiteSpace(memo) ? text : $"{text}: {memo}";
    }

    private void Complete(Entity<PaymentTerminalComponent> ent, EntityUid user, BankAccount owner, int amount, string? payerName)
    {
        _audio.PlayPvs(ent.Comp.PaidSound, ent);
        _popup.PopupEntity(Loc.GetString("payment-terminal-paid", ("amount", amount)), ent, user);
        _payroll.NotifyAccount(owner,
            Loc.GetString("payment-terminal-notification-header"),
            Loc.GetString("payment-terminal-notification-body", ("amount", amount), ("name", payerName ?? Loc.GetString("payment-terminal-cash"))));
        ClearCharge(ent);
    }

    private void Deny(Entity<PaymentTerminalComponent> ent, EntityUid user, string message)
    {
        _audio.PlayPvs(ent.Comp.DenySound, ent);
        _popup.PopupEntity(message, ent, user);
    }
}
