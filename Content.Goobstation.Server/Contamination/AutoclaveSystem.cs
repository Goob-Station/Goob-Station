using Content.Goobstation.Server.Stains;
using Content.Goobstation.Shared.Contamination;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Storage.Components;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Contamination;

public sealed partial class AutoclaveSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ContaminationSystem _contamination = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private StainSystem _stains = default!;

    private static readonly ProtoId<DamageTypePrototype> Heat = "Heat";

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<AutoclaveComponent> ent, ref MapInitEvent args)
    {
        _appearance.SetData(ent, AutoclaveVisuals.Running, ent.Comp.Running);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<AutoclaveComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || ent.Comp.Running)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("autoclave-start-verb"),
            Act = () => TryStart(ent, user),
        });
    }

    [SubscribeLocalEvent]
    private void OnOpenAttempt(Entity<AutoclaveComponent> ent, ref StorageOpenAttemptEvent args)
    {
        if (!ent.Comp.Running)
            return;

        args.Cancelled = true;
        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString("autoclave-locked"), ent, args.User);
    }

    public bool TryStart(Entity<AutoclaveComponent> ent, EntityUid user)
    {
        if (ent.Comp.Running || !TryComp<EntityStorageComponent>(ent, out var storage))
            return false;

        if (storage.Open)
        {
            _popup.PopupEntity(Loc.GetString("autoclave-open"), ent, user);
            return false;
        }

        if (storage.Contents.ContainedEntities.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("autoclave-empty"), ent, user);
            return false;
        }

        if (!_power.IsPowered(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("autoclave-unpowered"), ent, user);
            return false;
        }

        ent.Comp.Running = true;
        ent.Comp.EndTime = _timing.CurTime + ent.Comp.Duration;
        ent.Comp.Stream = _audio.PlayPvs(ent.Comp.RunningSound, ent)?.Entity;
        Dirty(ent);
        _appearance.SetData(ent, AutoclaveVisuals.Running, true);
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<AutoclaveComponent>();
        while (query.MoveNext(out var uid, out var autoclave))
        {
            if (!autoclave.Running)
                continue;

            if (!_power.IsPowered(uid))
                Stop((uid, autoclave), false);
            else if (now >= autoclave.EndTime)
                Stop((uid, autoclave), true);
        }
    }

    private void Stop(Entity<AutoclaveComponent> ent, bool finished)
    {
        ent.Comp.Running = false;
        ent.Comp.Stream = _audio.Stop(ent.Comp.Stream);
        Dirty(ent);
        _appearance.SetData(ent, AutoclaveVisuals.Running, false);

        if (!finished || !TryComp<EntityStorageComponent>(ent, out var storage))
            return;

        foreach (var contained in storage.Contents.ContainedEntities)
        {
            Sterilize(ent, contained);
        }

        _audio.PlayPvs(ent.Comp.DoneSound, ent);
    }

    private void Sterilize(Entity<AutoclaveComponent> autoclave, EntityUid uid)
    {
        if (HasComp<MobStateComponent>(uid))
        {
            var damage = new DamageSpecifier(_proto.Index(Heat), FixedPoint2.New(autoclave.Comp.LivingHeatDamage));
            _damageable.TryChangeDamage(uid, damage, true, origin: autoclave.Owner);
            return;
        }

        _stains.Scrub(uid);
        _contamination.Sterilize(uid);

        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var nested in container.ContainedEntities)
            {
                Sterilize(autoclave, nested);
            }
        }
    }
}
