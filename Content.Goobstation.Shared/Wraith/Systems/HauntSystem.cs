using Content.Goobstation.Shared.Wraith.Components;
using Content.Goobstation.Shared.Wraith.Events;
using Content.Goobstation.Shared.Wraith.WraithPoints;
using Content.Shared.Actions;
using Content.Shared.Flash.Components;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Revenant.Components;
using Content.Shared.StatusEffect;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Content.Shared.FixedPoint;

namespace Content.Goobstation.Shared.Wraith.Systems;
//Partially ported from Impstation
public sealed partial class HauntSystem : EntitySystem
{
    [Dependency] private SharedInteractionSystem _interact = default!;
    [Dependency] private StatusEffectsSystem _statusEffectsOld = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private WraithPointsSystem _wraithPointsSystem = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popupSystem = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    private EntityQuery<HauntedComponent> _hauntQuery;
    private EntityQuery<WraithAbsorbableComponent> _wraithAbsorbableQuery;

    private readonly HashSet<Entity<HumanoidAppearanceComponent>> _humanoid = new();
    private readonly HashSet<Entity<StatusEffectsComponent>> _statusEffects = new();

    private static readonly ProtoId<StatusEffectPrototype> CorporealEffect = "Corporeal";

    public override void Initialize()
    {
        base.Initialize();

        _hauntQuery = GetEntityQuery<HauntedComponent>();
        _wraithAbsorbableQuery = GetEntityQuery<WraithAbsorbableComponent>();

        SubscribeLocalEvent<HauntComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<HauntComponent, ComponentShutdown>(OnComponentShutdown);

        SubscribeLocalEvent<HauntComponent, HauntEvent>(OnHaunt);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<HauntComponent>();
        while (query.MoveNext(out var uid, out var haunt))
        {
            if (_timing.CurTime >= haunt.NextHauntWpRegenUpdate && haunt.WpBoostActive)
                RemoveHauntWpBoost((uid, haunt));

            if (!haunt.Active)
                continue;

            if (_timing.CurTime >= haunt.NextHauntUpdate)
            {
                _statusEffectsOld.TryRemoveStatusEffect(uid, CorporealEffect);
                haunt.Active = false;
                _actions.StartUseDelay(haunt.ActionEnt);

                Dirty(uid, haunt);
            }

            // constantly check for witnesses
            if (_timing.CurTime >= haunt.WitnessNextUpdate)
            {
                _humanoid.Clear();
                _lookup.GetEntitiesInRange(Transform(uid).Coordinates, 10f, _humanoid); // 10f should cover your view-range
                foreach (var entity in _humanoid)
                {
                    // skip if we are already haunted, or if we cant be haunted
                    if (_hauntQuery.HasComp(entity) || !_wraithAbsorbableQuery.HasComp(entity) || _mobState.IsDead(entity))
                        continue;

                    if (!_interact.InRangeUnobstructed(uid, entity.Owner, 10f))
                        continue;

                    EnsureComp<HauntedComponent>(entity);
                    _wraithPointsSystem.AdjustWpGenerationRate(haunt.HauntWpRegenPerWitness, uid);
                    haunt.HauntWpRegenApplied += haunt.HauntWpRegenPerWitness;
                }

                haunt.WitnessNextUpdate = _timing.CurTime + haunt.WitnessUpdate;
                Dirty(uid, haunt);
            }
        }
    }

    /// <summary>
    /// Removes the temporary WP regeneration added by Haunt
    /// </summary>
    private void RemoveHauntWpBoost(Entity<HauntComponent> ent)
    {
        if (ent.Comp.HauntWpRegenApplied != FixedPoint2.Zero)
            _wraithPointsSystem.AdjustWpGenerationRate(-ent.Comp.HauntWpRegenApplied, ent.Owner);

        ent.Comp.HauntWpRegenApplied = FixedPoint2.Zero;
        ent.Comp.WpBoostActive = false;
        Dirty(ent);
    }

    private void OnHaunt(Entity<HauntComponent> ent, ref HauntEvent args)
    {
        if (ent.Comp.Active)
        {
            _statusEffectsOld.TryRemoveStatusEffect(ent.Owner, CorporealEffect);
            RemoveHauntWpBoost(ent);
            ent.Comp.Active = false;
            ent.Comp.WpBoostActive = false;
            args.Handled = true;
            Dirty(ent);

            return;
        }

        _popupSystem.PopupClient(Loc.GetString("wraith-haunt-show"), ent.Owner, ent.Owner, PopupType.MediumCaution);
        // flash people nearby

        _statusEffects.Clear();
        _lookup.GetEntitiesInRange(Transform(ent.Owner).Coordinates, 3f, _statusEffects);
        foreach (var entity in _statusEffects)
            _statusEffectsOld.TryAddStatusEffect<FlashedComponent>(entity,
                ent.Comp.FlashedId,
                ent.Comp.HauntFlashDuration,
                true);

        // we don't have corporeal so add it
        _statusEffectsOld.TryAddStatusEffect<CorporealComponent>(ent.Owner, CorporealEffect, ent.Comp.HauntCorporealDuration, true);

        var now = _timing.CurTime;

        // Start a fresh temporary boost for this activation.
        ent.Comp.HauntWpRegenApplied = FixedPoint2.Zero;
        ent.Comp.Active = true;
        ent.Comp.NextHauntUpdate = now + ent.Comp.HauntDuration;
        ent.Comp.WitnessNextUpdate = now + ent.Comp.WitnessUpdate;

        // boost wp regen per witness
        ent.Comp.NextHauntWpRegenUpdate = now + ent.Comp.HauntWpRegenDuration;
        ent.Comp.WpBoostActive = true;
        Dirty(ent);
    }

    private void OnMapInit(Entity<HauntComponent> ent, ref MapInitEvent args) =>
        _actions.AddAction(ent.Owner, ref ent.Comp.ActionEnt, ent.Comp.ActionId);

    private void OnComponentShutdown(Entity<HauntComponent> ent, ref ComponentShutdown args) =>
        _actions.RemoveAction(ent.Comp.ActionEnt);
}
