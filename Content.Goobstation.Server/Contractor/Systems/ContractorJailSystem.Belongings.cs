// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Goobstation.Server.Contractor.Components;
using Content.Server.Hands.Systems;
using Content.Server.Storage.EntitySystems;
using Content.Server._EinsteinEngines.Atmos.Components;
using Content.Shared.Body.Part;
using Content.Shared.Buckle;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Cuffs;
using Content.Shared.Cuffs.Components;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Item;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Respawn;
using Content.Shared.Salvage.Fulton;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared._DV.Carrying;
using Robust.Shared.Containers;

namespace Content.Goobstation.Server.Contractor.Systems;

public sealed partial class ContractorJailSystem
{
    [Dependency] private CarryingSystem _carrying = default!;
    [Dependency] private EntityStorageSystem _entityStorage = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SharedCuffableSystem _cuffable = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private SharedSubdermalImplantSystem _implant = default!;

    /// <summary>
    /// Taking off a suit can put other clothes back on, so it is repeated until nothing is left.
    /// </summary>
    private const int MaxStripPasses = 5;

    /// <summary>
    /// Frees a body from everything that holds it in place.
    /// </summary>
    private void ReleaseBody(EntityUid body)
    {
        // Otherwise the balloon would take the prisoner out of the jail.
        RemComp<FultonedComponent>(body);

        if (TryComp<BeingCarriedComponent>(body, out var carried))
            _carrying.DropCarried(carried.Carrier, body);

        if (TryComp<CarryingComponent>(body, out var carrying))
            _carrying.DropCarried(body, carrying.Carried);

        _buckle.Unbuckle(body, null);

        // Straight to the floor, a body bag can lie inside a crate.
        if (_container.TryGetContainingContainer(body, out var container))
            _container.Remove(body, container, force: true, destination: _transform.GetMoverCoordinates(body));

        if (!TryComp<CuffableComponent>(body, out var cuffable))
            return;

        foreach (var cuffs in _cuffable.GetAllCuffs((body, cuffable)).ToArray())
        {
            _cuffable.Uncuff(body, null, cuffs, cuffable);
        }
    }

    /// <summary>
    /// Moves the belongings and the dangerous implants of a prisoner to the storage.
    /// </summary>
    private void ConfiscateBelongings(Entity<ContractorJailComponent> ent, EntityUid body)
    {
        Strip(ent, body, item => StoreItem(ent, item));

        if (!TryComp<ImplantedComponent>(body, out var implanted))
            return;

        foreach (var implant in implanted.ImplantContainer.ContainedEntities.ToArray())
        {
            if (Prototype(implant) is { } proto && ent.Comp.ConfiscatedImplants.Contains(proto.ID))
                StoreImplant(ent, implant, implanted.ImplantContainer);
        }
    }

    /// <summary>
    /// Takes everything off a body except for the clothes the prisoner may keep.
    /// </summary>
    /// <param name="ent">The jail.</param>
    /// <param name="body">The body to strip.</param>
    /// <param name="onRemoved">Called for every removed item. The item lies next to the body at this moment.</param>
    private void Strip(Entity<ContractorJailComponent> ent, EntityUid body, Action<EntityUid> onRemoved)
    {
        foreach (var hand in _hands.EnumerateHands(body).ToArray())
        {
            if (_hands.TryGetHeldItem(body, hand, out var held)
                && !HasComp<UnremoveableComponent>(held)
                && _hands.TryDrop(body, hand, checkActionBlocker: false, doDropInteraction: false))
                HandleRemoved(held.Value, onRemoved);
        }

        // Some species burn in oxygen without their suits.
        var needsProtection = HasComp<IgniteFromGasComponent>(body);

        for (var pass = 0; pass < MaxStripPasses; pass++)
        {
            var worn = new List<(EntityUid Item, SlotDefinition Slot)>();
            if (_inventory.TryGetContainerSlotEnumerator(body, out var slots))
            {
                while (slots.NextItem(out var item, out var slot))
                {
                    if ((slot.SlotFlags & ent.Comp.KeptSlots) == 0
                        && !HasComp<UnremoveableComponent>(item)
                        && !HasComp<VirtualItemComponent>(item)
                        && !(needsProtection && HasComp<IgniteFromGasImmunityComponent>(item)))
                        worn.Add((item, slot));
                }
            }

            var removed = false;
            foreach (var (item, slot) in worn.OrderBy(entry => GetStripOrder(entry.Slot)))
            {
                // Could have been removed together with a previous item.
                if (!_inventory.TryGetSlotEntity(body, slot.Name, out var current) || current != item)
                    continue;

                if (!_inventory.TryUnequip(body, body, slot.Name, silent: true, force: true))
                    continue;

                removed = true;
                HandleRemoved(item, onRemoved);
            }

            if (!removed)
                break;
        }

        // Boots can hide a knife.
        var kept = _inventory.GetSlotEnumerator(body, ent.Comp.KeptSlots);
        while (kept.NextItem(out var item))
        {
            if (!TryComp<ItemSlotsComponent>(item, out var itemSlots))
                continue;

            foreach (var slot in itemSlots.Slots.Values)
            {
                if (slot is { Item: { } hidden, ContainerSlot: { } container }
                    && _container.Remove(hidden, container, force: true))
                    HandleRemoved(hidden, onRemoved);
            }
        }
    }

    private void HandleRemoved(EntityUid item, Action<EntityUid> onRemoved)
    {
        // Parts of a suit return into the suit by themselves.
        if (!TerminatingOrDeleted(item)
            && !HasComp<VirtualItemComponent>(item)
            && !_container.IsEntityInContainer(item))
            onRemoved(item);
    }

    /// <summary>
    /// Suits with deployable parts go first, then everything that would fall off together with another item.
    /// </summary>
    private static int GetStripOrder(SlotDefinition slot)
    {
        if ((slot.SlotFlags & SlotFlags.BACK) != 0)
            return 0;

        return slot.DependsOn != null || slot.DependsOnAll != null || slot.DependsOnAny != null ? 1 : 2;
    }

    private void StoreItem(Entity<ContractorJailComponent> ent, EntityUid item)
    {
        if (MustStay(item))
        {
            _transform.SetCoordinates(item, ent.Comp.PortalCoordinates);
            return;
        }

        ReleaseContents(ent, item);
        if (!_container.Insert(item, _container.GetContainer(ent.Comp.Storage, BelongingsContainer), force: true))
            Log.Error($"Failed to store {ToPrettyString(item)}.");
    }

    private void StoreImplant(Entity<ContractorJailComponent> ent, EntityUid implant, BaseContainer from)
    {
        ReleaseContents(ent, implant);

        // A storage implant drops its contents when it is removed, so remember where everything was.
        var contents = TryComp<StorageComponent>(implant, out var storage) ? storage.StoredItems.ToArray() : [];

        var implants = _container.GetContainer(ent.Comp.Storage, ImplantsContainer);
        if (!_container.Remove(implant, from, force: true) || !_container.Insert(implant, implants, force: true))
        {
            Log.Error($"Failed to store {ToPrettyString(implant)}.");
            return;
        }

        foreach (var (item, location) in contents)
        {
            if (TerminatingOrDeleted(item)
                || _storage.InsertAt((implant, storage), item, location, out _, playSound: false, stackAutomatically: false))
                continue;

            _container.TryRemoveFromContainer(item, force: true);
            StoreItem(ent, item);
        }
    }

    /// <summary>
    /// Leaves at the portal everything inside an item that must not disappear from the station.
    /// </summary>
    private void ReleaseContents(Entity<ContractorJailComponent> ent, EntityUid uid)
    {
        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in _container.GetAllContainers(uid, manager).ToArray())
        {
            foreach (var contained in container.ContainedEntities.ToArray())
            {
                if (MustStay(contained))
                    _container.Remove(contained, container, force: true, destination: ent.Comp.PortalCoordinates);
                else
                    ReleaseContents(ent, contained);
            }
        }
    }

    /// <summary>
    /// Whether an entity is a creature, has a player in it, or is needed on the station like the nuclear disk.
    /// </summary>
    private bool MustStay(EntityUid uid)
    {
        return HasComp<MobStateComponent>(uid)
               || HasComp<SpecialRespawnComponent>(uid)
               || TryComp<MindContainerComponent>(uid, out var mind) && mind.HasMind;
    }

    /// <summary>
    /// Moves everything the prisoner had to the closet, including what they lost in the jail.
    /// </summary>
    private void ReturnBelongings(Entity<ContractorJailComponent> ent, EntityUid? prisoner, EntityUid closet)
    {
        var items = _container.GetContainer(ent.Comp.Storage, BelongingsContainer).ContainedEntities.ToList();

        // The implants are only left here if there was no body to put them back into.
        foreach (var implant in _container.GetContainer(ent.Comp.Storage, ImplantsContainer).ContainedEntities)
        {
            if (TryComp<StorageComponent>(implant, out var hidden))
                items.AddRange(hidden.StoredItems.Keys);
        }

        // Clothes that were taken off, severed limbs and so on.
        var query = EntityQueryEnumerator<TransformComponent>();
        while (query.MoveNext(out var uid, out var xform))
        {
            if (xform.MapUid == ent.Comp.JailMap
                && uid != prisoner
                && !xform.Anchored
                && IsLostProperty(ent, uid))
                items.Add(uid);
        }

        foreach (var item in items)
        {
            // Everything in the storage was there before the jail.
            if (Transform(item).MapUid == ent.Comp.JailMap)
                RemoveForeignContents(ent, item);
        }

        foreach (var item in items)
        {
            PutInCloset(item, closet);
        }
    }

    /// <summary>
    /// Remembers what the prisoner arrived with.
    /// </summary>
    private void AddPrisonerProperty(Entity<ContractorJailComponent> ent, EntityUid parent)
    {
        var children = Transform(parent).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            ent.Comp.PrisonerProperty.Add(child);
            AddPrisonerProperty(ent, child);
        }
    }

    /// <summary>
    /// Whether an entity in the jail has to be returned separately: it lies on the floor or is hidden in the furniture.
    /// </summary>
    private bool IsLostProperty(Entity<ContractorJailComponent> ent, EntityUid uid)
    {
        var isCreature = HasComp<MobStateComponent>(uid) || HasComp<BodyPartComponent>(uid);
        if (!isCreature && !HasComp<ItemComponent>(uid))
            return false;

        var owned = ent.Comp.PrisonerProperty.Contains(uid);
        if (_container.TryGetContainingContainer(uid, out var container))
            return owned && !ent.Comp.PrisonerProperty.Contains(container.Owner);

        return owned || isCreature;
    }

    /// <summary>
    /// Takes off clothes from the jail and empties the prisoner's own ones.
    /// </summary>
    private void RemoveForeignClothes(Entity<ContractorJailComponent> ent, EntityUid body)
    {
        var worn = new List<(EntityUid Item, string Slot)>();
        if (_inventory.TryGetContainerSlotEnumerator(body, out var slots))
        {
            while (slots.NextItem(out var item, out var slot))
            {
                if (!HasComp<UnremoveableComponent>(item) && !HasComp<VirtualItemComponent>(item))
                    worn.Add((item, slot.Name));
            }
        }

        foreach (var (item, slot) in worn)
        {
            if (ent.Comp.PrisonerProperty.Contains(item))
                RemoveForeignContents(ent, item);
            else
                _inventory.TryUnequip(body, body, slot, silent: true, force: true);
        }
    }

    /// <summary>
    /// Takes out everything the prisoner could have hidden in their belongings while in the jail.
    /// </summary>
    private void RemoveForeignContents(Entity<ContractorJailComponent> ent, EntityUid uid)
    {
        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in _container.GetAllContainers(uid, manager).ToArray())
        {
            foreach (var contained in container.ContainedEntities.ToArray())
            {
                if (ent.Comp.PrisonerProperty.Contains(contained))
                    RemoveForeignContents(ent, contained);
                else if (HasComp<ItemComponent>(contained) && !HasComp<BodyPartComponent>(contained))
                    _container.Remove(contained, container, force: true);
            }
        }
    }

    private void PutInCloset(EntityUid uid, EntityUid closet)
    {
        _container.TryRemoveFromContainer(uid, force: true);
        if (!_entityStorage.Insert(uid, closet))
            _transform.SetCoordinates(uid, Transform(closet).Coordinates);
    }
}
