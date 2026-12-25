using Content.Goobstation.Shared.Economy;
using Content.Server.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.Storage;
using Content.Shared.Tag;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;

namespace Content.Goobstation.Server.Economy;

public sealed partial class TrashRecyclerSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TrashRecyclerComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<TrashRecyclerComponent, BeforeActivatableUIOpenEvent>(OnOpen);
        SubscribeLocalEvent<TrashRecyclerComponent, CashCreditChangedEvent>(OnCreditChanged);
        SubscribeLocalEvent<TrashRecyclerComponent, TrashRecyclerDepositMessage>(OnDeposit);
    }

    private void OnInteractUsing(Entity<TrashRecyclerComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<CashCreditComponent>(ent, out var credit))
            return;

        var count = 0;
        if (_tag.HasTag(args.Used, ent.Comp.TrashTag))
        {
            QueueDel(args.Used);
            count = 1;
        }
        else if (TryComp<StorageComponent>(args.Used, out var storage))
        {
            foreach (var item in storage.Container.ContainedEntities)
            {
                if (!_tag.HasTag(item, ent.Comp.TrashTag))
                    continue;

                QueueDel(item);
                count++;
            }
        }

        if (count == 0)
            return;

        args.Handled = true;
        var payout = count * ent.Comp.PayPerItem;
        credit.Credit += payout;
        Dirty(ent, credit);
        _audio.PlayPvs(ent.Comp.RecycleSound, ent);
        UpdateUi(ent);
    }

    private void OnOpen(Entity<TrashRecyclerComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateUi(ent);
    }

    private void OnCreditChanged(Entity<TrashRecyclerComponent> ent, ref CashCreditChangedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnDeposit(Entity<TrashRecyclerComponent> ent, ref TrashRecyclerDepositMessage args)
    {
        if (!TryComp<CashCreditComponent>(ent, out var credit) || credit.Credit <= 0)
            return;

        if (!_bank.TryGetUserAccount(args.Actor, out var account, out var station, out _))
            return;

        var amount = credit.Credit;
        credit.Credit = 0;
        Dirty(ent, credit);
        _bank.ChangeBalance(station.Value, account, amount, Loc.GetString("bank-transaction-recycling"));
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):actor} deposited {amount} spesos of recycling credit into account {account.Number}");
        UpdateUi(ent);
    }

    private void UpdateUi(Entity<TrashRecyclerComponent> ent)
    {
        var credit = CompOrNull<CashCreditComponent>(ent)?.Credit ?? 0;
        _ui.SetUiState(ent.Owner, TrashRecyclerUiKey.Key, new TrashRecyclerBuiState(credit, ent.Comp.PayPerItem));
    }
}
