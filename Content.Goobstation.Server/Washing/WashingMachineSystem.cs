using System.Linq;
using Content.Goobstation.Server.Stains;
using Content.Goobstation.Shared.Washing;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Emag.Systems;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.PDA;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Storage.Components;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Washing;

public sealed partial class WashingMachineSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private StainSystem _stains = default!;
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedAccessSystem _access = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<WashingMachineComponent> ent, ref MapInitEvent args)
    {
        UpdateVisuals(ent);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<WashingMachineComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || ent.Comp.Running)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("washing-machine-start-verb"),
            Act = () => TryStart(ent, user),
        });
    }

    [SubscribeLocalEvent]
    private void OnEmagged(Entity<WashingMachineComponent> ent, ref GotEmaggedEvent args)
    {
        if (!_emag.CompareFlag(args.Type, EmagType.Interaction) || _emag.CheckFlag(ent, EmagType.Interaction))
            return;

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnOpenAttempt(Entity<WashingMachineComponent> ent, ref StorageOpenAttemptEvent args)
    {
        if (!ent.Comp.Running)
            return;

        args.Cancelled = true;
        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString("washing-machine-locked"), ent, args.User);
    }

    public bool TryStart(Entity<WashingMachineComponent> ent, EntityUid user)
    {
        if (ent.Comp.Running || !TryComp<EntityStorageComponent>(ent, out var storage))
            return false;

        if (storage.Open)
        {
            _popup.PopupEntity(Loc.GetString("washing-machine-open"), ent, user);
            return false;
        }

        if (storage.Contents.ContainedEntities.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("washing-machine-empty"), ent, user);
            return false;
        }

        if (!_power.IsPowered(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("washing-machine-unpowered"), ent, user);
            return false;
        }

        var bloody = false;
        foreach (var contained in storage.Contents.ContainedEntities)
        {
            bloody |= _stains.HasBlood(contained);
        }

        ent.Comp.Running = true;
        ent.Comp.Bloody = bloody;
        ent.Comp.EndTime = _timing.CurTime + ent.Comp.Duration;
        ent.Comp.NextTick = _timing.CurTime + ent.Comp.TickInterval;
        ent.Comp.Stream = _audio.PlayPvs(ent.Comp.RunningSound, ent)?.Entity;
        Dirty(ent);
        UpdateVisuals(ent);
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<WashingMachineComponent>();
        while (query.MoveNext(out var uid, out var machine))
        {
            if (!machine.Running)
                continue;

            if (!_power.IsPowered(uid))
            {
                Stop((uid, machine), false);
                continue;
            }

            if (now >= machine.NextTick)
            {
                machine.NextTick = now + machine.TickInterval;
                Tumble((uid, machine));
            }

            if (now >= machine.EndTime)
                Stop((uid, machine), true);
        }
    }

    private void Stop(Entity<WashingMachineComponent> ent, bool finished)
    {
        ent.Comp.Running = false;
        ent.Comp.Stream = _audio.Stop(ent.Comp.Stream);

        if (finished && TryComp<EntityStorageComponent>(ent, out var storage))
        {
            foreach (var contained in storage.Contents.ContainedEntities)
            {
                if (HasComp<InventoryComponent>(contained))
                    _stains.WashMob(contained, 1f, true);
                else
                    _stains.Wash(contained, 1f);

                _stains.CleanResidue(contained, ent.Comp.ResidueWash);
                _stains.CleanForensics(contained, true, true, true, true);
                Wipe(contained);
            }

            _audio.PlayPvs(ent.Comp.DoneSound, ent);
        }

        Dirty(ent);
        UpdateVisuals(ent);
    }

    private void Tumble(Entity<WashingMachineComponent> ent)
    {
        if (!TryComp<EntityStorageComponent>(ent, out var storage))
            return;

        var emagged = _emag.CheckFlag(ent, EmagType.Interaction);
        foreach (var contained in storage.Contents.ContainedEntities.ToArray())
        {
            if (!HasComp<MobStateComponent>(contained))
                continue;

            _stamina.TakeStaminaDamage(contained, ent.Comp.StaminaPerTick);
            if (emagged)
                _damageable.TryChangeDamage(contained, ent.Comp.EmaggedDamagePerTick, true, origin: ent);
        }
    }

    private void Wipe(EntityUid item)
    {
        if (TryComp<PdaComponent>(item, out var pda) && pda.ContainedId is { } pdaId)
            WipeId(pdaId);

        WipeId(item);
    }

    private void WipeId(EntityUid id)
    {
        if (!HasComp<IdCardComponent>(id))
            return;

        _idCard.TryChangeFullName(id, null);
        _idCard.TryChangeJobTitle(id, null);
        if (HasComp<AccessComponent>(id))
            _access.TrySetTags(id, Array.Empty<Robust.Shared.Prototypes.ProtoId<Content.Shared.Access.AccessLevelPrototype>>());
    }

    private void UpdateVisuals(Entity<WashingMachineComponent> ent)
    {
        _appearance.SetData(ent, WashingMachineVisuals.Running, ent.Comp.Running);
        _appearance.SetData(ent, WashingMachineVisuals.Bloody, ent.Comp.Bloody);
    }
}
