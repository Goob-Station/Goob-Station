using Content.Goobstation.Common.Economy;
using Content.Goobstation.Shared.Economy;
using Content.Server.Administration.Logs;
using Content.Server.Popups;
using Content.Shared.Database;
using Robust.Shared.Random;

namespace Content.Goobstation.Server.Economy;

public sealed partial class NanoChatMoneySystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private PopupSystem _popup = default!;

    private const int MaxTransfer = 10000;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NanoChatMoneySendEvent>(OnSend);
        SubscribeLocalEvent<NanoChatMoneyResolveEvent>(OnResolve);
    }

    private void OnSend(ref NanoChatMoneySendEvent args)
    {
        if (args.Amount <= 0 || args.Amount > MaxTransfer)
            return;

        if (!_bank.TryGetAccount(args.SenderCard, out var account, out var station))
        {
            _popup.PopupCursor(Loc.GetString("nano-chat-money-no-account"), args.Actor);
            return;
        }

        if (!_bank.TryWithdraw(station.Value, account, args.Amount, Loc.GetString("bank-transaction-nanochat-out", ("number", args.RecipientNumber))))
        {
            _popup.PopupCursor(Loc.GetString("nano-chat-money-insufficient", ("amount", args.Amount), ("balance", account.Balance)), args.Actor);
            return;
        }

        int id;
        do
        {
            id = _random.Next(1, int.MaxValue);
        }
        while (TryFindTransfer(id, out _, out _));

        station.Value.Comp.PendingTransfers[id] = new PendingTransfer
        {
            FromAccount = account.Number,
            FromNumber = args.SenderNumber,
            ToNumber = args.RecipientNumber,
            Amount = args.Amount,
        };
        args.TransferId = id;

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):user} escrowed {args.Amount} spesos from account {account.Number} for NanoChat #{args.RecipientNumber:D4} (transfer {id})");
    }

    private void OnResolve(ref NanoChatMoneyResolveEvent args)
    {
        if (!TryFindTransfer(args.TransferId, out var transfer, out var station))
            return;

        var isRecipient = args.CardNumber == transfer.ToNumber;
        var isSender = args.CardNumber == transfer.FromNumber;
        if (!isRecipient && !isSender)
            return;

        if (args.Accept)
        {
            if (!isRecipient)
                return;

            if (!_bank.TryGetAccount(args.Card, out var recipient, out var recipientStation))
            {
                _popup.PopupCursor(Loc.GetString("nano-chat-money-no-account"), args.Actor);
                return;
            }

            var senderName = _bank.TryFindAccount(transfer.FromAccount, out var sender, out _) ? sender.OwnerName : $"#{transfer.FromNumber:D4}";
            _bank.ChangeBalance(recipientStation.Value, recipient, transfer.Amount, Loc.GetString("bank-transaction-nanochat-in", ("name", senderName)));
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{ToPrettyString(args.Actor):user} accepted NanoChat transfer {args.TransferId} of {transfer.Amount} spesos into account {recipient.Number}");
        }
        else
        {
            if (_bank.TryFindAccount(transfer.FromAccount, out var sender, out var senderStation))
                _bank.ChangeBalance(senderStation.Value, sender, transfer.Amount, Loc.GetString("bank-transaction-nanochat-refund"));

            args.Cancelled = isSender && !isRecipient;
        }

        station.Comp.PendingTransfers.Remove(args.TransferId);
        args.Resolved = true;
    }

    private bool TryFindTransfer(int id, out PendingTransfer transfer, out Entity<StationEconomyComponent> station)
    {
        var query = EntityQueryEnumerator<StationEconomyComponent>();
        while (query.MoveNext(out var uid, out var economy))
        {
            if (!economy.PendingTransfers.TryGetValue(id, out var found))
                continue;

            transfer = found;
            station = (uid, economy);
            return true;
        }

        transfer = default!;
        station = default;
        return false;
    }
}
