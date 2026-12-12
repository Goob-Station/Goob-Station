// SPDX-FileCopyrightText: 2025 Capibara Station Contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.IntegrationTests.Tests.Interaction;
using Content.Server._Capibara.Economy;
using Content.Shared._Capibara.Economy.Components;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Content.Shared.VendingMachines;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Capibara.Economy;

/// <summary>
/// Headless tests for the vending-machine payment path. Reproduces the reported bug
/// "machine says not enough money even though my card has a balance" by building a
/// realistic buyer (humanoid with an "id" slot holding a funded ID card / PDA) and
/// driving the same code the vending machine uses to charge the player.
/// </summary>
public sealed class CapibaraVendingInteractionTest : InteractionTest
{
    private const string BuyerProtoId = "MobHuman";
    private const string IdCardProtoId = "PassengerIDCard";
    private const string PdaProtoId = "PassengerPDA";

    /// <summary>Spawns a humanoid buyer at the target tile.</summary>
    private async Task<EntityUid> SpawnBuyer()
    {
        var buyer = EntityUid.Invalid;
        await Server.WaitPost(() =>
        {
            buyer = SEntMan.SpawnEntity(BuyerProtoId, SEntMan.GetCoordinates(TargetCoords));
        });
        await RunTicks(5);
        return buyer;
    }

    /// <summary>Case A: a raw funded ID card sitting directly in the buyer's "id" slot.</summary>
    [Test]
    public async Task RawIdCardInSlotHasFunds()
    {
        await SpawnTarget("APCBasic"); // just need a target tile/coords
        var buyer = await SpawnBuyer();

        var bank = SEntMan.System<CapibaraBankSystem>();
        var inv = SEntMan.System<InventorySystem>();

        EntityUid card = EntityUid.Invalid;
        await Server.WaitPost(() =>
        {
            card = SEntMan.SpawnEntity(IdCardProtoId, SEntMan.GetCoordinates(TargetCoords));
            SEntMan.EnsureComponent<BankAccountComponent>(card).Balance = 1000;
            Assert.That(inv.TryEquip(buyer, card, "id", silent: true, force: true),
                "Failed to equip raw ID card into the buyer's id slot.");
        });
        await RunTicks(5);

        // This is exactly what the vending machine calls.
        bool ok = false;
        await Server.WaitPost(() => ok = bank.TryBankWithdrawFromPlayer(buyer, 50));

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True, "Withdraw failed even though the raw ID card in the id slot has 1000.");
            Assert.That(SEntMan.GetComponent<BankAccountComponent>(card).Balance, Is.EqualTo(950),
                "Balance not reduced by the charged amount.");
        });
    }

    /// <summary>Case B: funded ID card inside a PDA, PDA equipped in the "id" slot (the real loadout).</summary>
    [Test]
    public async Task PdaContainedIdCardHasFunds()
    {
        await SpawnTarget("APCBasic");
        var buyer = await SpawnBuyer();

        var bank = SEntMan.System<CapibaraBankSystem>();
        var inv = SEntMan.System<InventorySystem>();

        EntityUid card = EntityUid.Invalid;
        EntityUid pda = EntityUid.Invalid;
        await Server.WaitPost(() =>
        {
            var coords = SEntMan.GetCoordinates(TargetCoords);
            card = SEntMan.SpawnEntity(IdCardProtoId, coords);
            SEntMan.EnsureComponent<BankAccountComponent>(card).Balance = 1000;

            pda = SEntMan.SpawnEntity(PdaProtoId, coords);
            // SharedPdaSystem sets ContainedId to the inserted card; replicate that state directly
            // (in-test container insertion is finicky, but the real game always has an ID in the PDA).
            SEntMan.GetComponent<PdaComponent>(pda).ContainedId = card;

            Assert.That(inv.TryEquip(buyer, pda, "id", silent: true, force: true),
                "Failed to equip PDA into the buyer's id slot.");
        });
        await RunTicks(5);

        // Sanity: the PDA reports the contained ID so GetIdCardFromPlayer can find it.
        Assert.That(SEntMan.GetComponent<PdaComponent>(pda).ContainedId, Is.EqualTo(card),
            "PDA.ContainedId was not set.");

        bool ok = false;
        await Server.WaitPost(() => ok = bank.TryBankWithdrawFromPlayer(buyer, 50));

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True, "Withdraw failed even though the PDA-contained ID card has 1000.");
            Assert.That(SEntMan.GetComponent<BankAccountComponent>(card).Balance, Is.EqualTo(950),
                "Balance not reduced by the charged amount.");
        });
    }

    /// <summary>Case C: full end-to-end vend through AuthorizedVend with a funded buyer.</summary>
    [Test]
    public async Task EndToEndVendChargesAccount()
    {
        await SpawnTarget("VendingMachineCola");
        await RunTicks(10); // let MapInit restock the inventory
        var machine = SEntMan.GetEntity(Target!.Value);

        var buyer = await SpawnBuyer();
        var inv = SEntMan.System<InventorySystem>();
        var vending = SEntMan.System<SharedVendingMachineSystem>();

        EntityUid card = EntityUid.Invalid;
        string itemId = string.Empty;
        await Server.WaitPost(() =>
        {
            card = SEntMan.SpawnEntity(IdCardProtoId, SEntMan.GetCoordinates(TargetCoords));
            SEntMan.EnsureComponent<BankAccountComponent>(card).Balance = 1000;
            Assert.That(inv.TryEquip(buyer, card, "id", silent: true, force: true),
                "Failed to equip ID card into the buyer's id slot.");

            // Price this vendor and pick an in-stock item.
            var price = SEntMan.EnsureComponent<VendingMachinePriceComponent>(machine);
            price.DefaultPrice = 50;

            var vendComp = SEntMan.GetComponent<VendingMachineComponent>(machine);
            foreach (var (id, entry) in vendComp.Inventory)
            {
                if (entry.Amount > 0)
                {
                    itemId = id;
                    break;
                }
            }
            Assert.That(itemId, Is.Not.Empty, "Vending machine had no in-stock item to buy.");

            vending.AuthorizedVend(machine, buyer, InventoryType.Regular, itemId, vendComp);
        });
        await RunTicks(10);

        Assert.That(SEntMan.GetComponent<BankAccountComponent>(card).Balance, Is.EqualTo(950),
            "End-to-end vend did not charge the buyer's account by the item price.");
    }
}
