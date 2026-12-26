// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Server.Contractor.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared.Atmos.Components;
using Content.Shared.Body.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared._Shitmed.Damage;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Systems;
using Content.Shared._Shitmed.Targeting;

namespace Content.Goobstation.Server.Contractor.Systems;

public sealed partial class ContractorJailSystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private GasTankSystem _gasTank = default!;
    [Dependency] private MobThresholdSystem _mobThreshold = default!;
    [Dependency] private RespiratorSystem _respirator = default!;
    [Dependency] private WoundSystem _wound = default!;

    private const string MaskSlot = "mask";

    /// <summary>
    /// Healing is split between body parts and can leave some damage, so it is repeated a few times.
    /// </summary>
    private const int MaxHealAttempts = 3;

    /// <summary>
    /// Gives a mask and a suitable gas tank to a prisoner who cannot breathe the air of the jail.
    /// </summary>
    private void ProvideBreathing(Entity<ContractorJailComponent> ent, EntityUid body)
    {
        if (!TryComp<RespiratorComponent>(body, out var respirator)
            || _respirator.CanMetabolizeInhaledAir((body, respirator)))
            return;

        var coordinates = Transform(body).Coordinates;
        foreach (var proto in ent.Comp.GasTanks)
        {
            var tank = SpawnAtPosition(proto, coordinates);
            if (!TryComp<GasTankComponent>(tank, out var tankComp)
                || !_respirator.CanMetabolizeInhaledAir((body, respirator), tankComp.Air))
            {
                Del(tank);
                continue;
            }

            var mask = SpawnAtPosition(ent.Comp.BreathMask, coordinates);

            // Some species keep their own helmet, which already works as a mask.
            _inventory.TryEquip(body, mask, MaskSlot, silent: true, force: true);
            EquipTank(body, tank);
            _gasTank.ConnectToInternals((tank, tankComp), body);
            return;
        }
    }

    /// <summary>
    /// Puts a tank where it will not be dropped by a paralyzed prisoner.
    /// </summary>
    private void EquipTank(EntityUid body, EntityUid tank)
    {
        if (_inventory.TryGetSlots(body, out var slots))
        {
            foreach (var slot in slots)
            {
                if ((slot.SlotFlags & (SlotFlags.POCKET | SlotFlags.BELT)) != 0
                    && _inventory.TryEquip(body, tank, slot.Name, silent: true, force: true))
                    return;
            }
        }

        _hands.TryPickupAnyHand(body, tank, checkActionBlocker: false);
    }

    /// <summary>
    /// Heals a prisoner just enough to survive the sentence without help.
    /// Does not replace lost organs, those who are dying without them die in the jail as well.
    /// </summary>
    private void Stabilize(Entity<ContractorJailComponent> ent, EntityUid body)
    {
        // The bleeding of a body is calculated from its wounds, so they have to be closed first.
        foreach (var (part, _) in _body.GetBodyChildren(body))
        {
            _wound.TryHaltAllBleeding(part);
        }

        if (TryComp<BloodstreamComponent>(body, out var bloodstream))
        {
            _bloodstream.TryModifyBleedAmount((body, bloodstream), -bloodstream.BleedAmount);

            var missing = 1f - _bloodstream.GetBloodLevel((body, bloodstream));
            if (missing > 0f)
                _bloodstream.TryModifyBloodLevel((body, bloodstream), bloodstream.BloodReferenceSolution.Volume * missing);
        }

        if (!TryComp<DamageableComponent>(body, out var damageable)
            || !_mobThreshold.TryGetThresholdForState(body, MobState.Critical, out var threshold))
            return;

        var limit = threshold.Value.Float() * ent.Comp.StabilizedDamageFraction;
        for (var i = 0; i < MaxHealAttempts; i++)
        {
            var total = damageable.TotalDamage.Float();
            if (total <= 0f || total <= limit && !_mobState.IsCritical(body))
                return;

            var healed = damageable.Damage * -MathF.Max(1f - limit / total, ent.Comp.StabilizedDamageFraction);
            _damageable.TryChangeDamage((body, damageable),
                healed,
                ignoreResistances: true,
                interruptsDoAfters: false,
                targetPart: TargetBodyPart.All,
                ignoreBlockers: true,
                splitDamage: SplitDamageBehavior.SplitEnsureAll,
                canMiss: false);
        }
    }

    /// <summary>
    /// Leaves traces of the interrogation without putting the prisoner in danger.
    /// </summary>
    private void Injure(Entity<ContractorJailComponent> ent, EntityUid body)
    {
        if (!TryComp<DamageableComponent>(body, out var damageable)
            || !_mobThreshold.TryGetThresholdForState(body, MobState.Critical, out var threshold))
            return;

        var allowed = threshold.Value.Float() * ent.Comp.MaxReturnDamageFraction - damageable.TotalDamage.Float();
        var planned = ent.Comp.ReturnDamage.GetTotal().Float();
        if (allowed <= 0f || planned <= 0f)
            return;

        _damageable.TryChangeDamage((body, damageable),
            ent.Comp.ReturnDamage * MathF.Min(1f, allowed / planned),
            ignoreResistances: true,
            interruptsDoAfters: false,
            targetPart: TargetBodyPart.Chest,
            canMiss: false);
    }
}
