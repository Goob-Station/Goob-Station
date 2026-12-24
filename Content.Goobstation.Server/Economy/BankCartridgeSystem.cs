using System.Diagnostics.CodeAnalysis;
using Content.Goobstation.Shared.Economy;
using Content.Server.CartridgeLoader;
using Content.Shared.CartridgeLoader;
using Content.Shared.PDA;
using Robust.Shared.Containers;

namespace Content.Goobstation.Server.Economy;

public sealed partial class BankCartridgeSystem : EntitySystem
{
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BankCartridgeComponent, CartridgeUiReadyEvent>(OnUiReady);
        SubscribeLocalEvent<BankAccountChangedEvent>(OnAccountChanged);
    }

    private void OnUiReady(Entity<BankCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        UpdateUi(args.Loader);
    }

    private void OnAccountChanged(ref BankAccountChangedEvent args)
    {
        if (args.Account.Card is not { } card
            || !_container.TryGetContainingContainer(card, out var container)
            || !TryComp<CartridgeLoaderComponent>(container.Owner, out var loader)
            || !HasComp<BankCartridgeComponent>(loader.ActiveProgram))
            return;

        UpdateUi(container.Owner);
    }

    private bool TryGetLoaderAccount(EntityUid loader, [NotNullWhen(true)] out BankAccount? account, [NotNullWhen(true)] out Entity<StationEconomyComponent>? station)
    {
        account = null;
        station = null;
        return TryComp<PdaComponent>(loader, out var pda)
               && pda.ContainedId is { } id
               && _bank.TryGetAccount(id, out account, out station);
    }

    private void UpdateUi(EntityUid loader)
    {
        BankCartridgeUiState state;
        if (TryGetLoaderAccount(loader, out var account, out var station))
        {
            _bank.SyncFromCard(station.Value, account);
            state = new BankCartridgeUiState(true,
                account.OwnerName,
                account.Number,
                account.Balance,
                account.LastPaycheck,
                station.Value.Comp.NextPayday,
                new List<BankTransaction>(account.History));
        }
        else
        {
            state = new BankCartridgeUiState(false, string.Empty, 0, 0, 0, null, new List<BankTransaction>());
        }

        _cartridgeLoader.UpdateCartridgeUiState(loader, state);
    }
}
