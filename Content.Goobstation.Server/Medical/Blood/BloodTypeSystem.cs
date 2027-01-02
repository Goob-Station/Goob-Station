using Content.Goobstation.Server.Medical.Heart;
using Content.Goobstation.Shared.Medical.Blood;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Blood;

public sealed partial class BloodTypeSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private HeartRateSystem _heart = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private static readonly ProtoId<DamageTypePrototype> Poison = "Poison";
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PopupInterval = TimeSpan.FromSeconds(10);
    private static readonly FixedPoint2 RejectedPerUpdate = 4;

    private const float PoisonPerUnit = 0.25f;
    private const float RejectionRate = 8f;
    private const float RejectionRateCap = 140f;

    private readonly List<Entity<BloodstreamComponent>> _bodies = new();
    private readonly List<ReagentQuantity> _foreign = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _bodies.Clear();
        var query = EntityQueryEnumerator<BloodstreamComponent>();
        while (query.MoveNext(out var uid, out var blood))
        {
            _bodies.Add((uid, blood));
        }

        foreach (var ent in _bodies)
        {
            UpdateBlood(ent);
        }
    }

    public BloodType GetBloodType(BloodstreamComponent blood)
    {
        var contents = blood.BloodReferenceSolution.Contents;
        return contents.Count == 0 ? BloodType.None : BloodTypes.FromData(contents[0].Reagent.Data);
    }

    private void UpdateBlood(Entity<BloodstreamComponent> ent)
    {
        if (!_solution.TryGetSolution(ent.Owner, ent.Comp.BloodSolutionName, out var entity, out var solution))
            return;

        _foreign.Clear();
        foreach (var reagent in solution.Contents)
        {
            if (TryGetOwnBlood(ent.Comp, reagent.Reagent, out var own) && !own.Equals(reagent.Reagent))
                _foreign.Add(reagent);
        }

        if (_foreign.Count == 0)
            return;

        var type = GetBloodType(ent.Comp);
        var rejected = FixedPoint2.Zero;
        foreach (var (reagent, quantity) in _foreign)
        {
            if (BloodTypes.CanReceive(type, BloodTypes.FromData(reagent.Data)))
                Accept(ent.Comp, entity.Value, reagent, quantity);
            else if (rejected < RejectedPerUpdate)
                rejected += _solution.RemoveReagent(entity.Value, reagent, FixedPoint2.Min(quantity, RejectedPerUpdate - rejected));
        }

        if (rejected > FixedPoint2.Zero && !_mobState.IsDead(ent))
            Reject(ent, rejected);
    }

    private static bool TryGetOwnBlood(BloodstreamComponent blood, ReagentId reagent, out ReagentId own)
    {
        foreach (var reference in blood.BloodReferenceSolution.Contents)
        {
            if (reference.Reagent.Prototype != reagent.Prototype)
                continue;

            own = reference.Reagent;
            return true;
        }

        own = default;
        return false;
    }

    private void Accept(BloodstreamComponent blood, Entity<SolutionComponent> solution, ReagentId reagent, FixedPoint2 quantity)
    {
        if (!TryGetOwnBlood(blood, reagent, out var own))
            return;

        var removed = _solution.RemoveReagent(solution, reagent, quantity);
        if (removed > FixedPoint2.Zero)
            _solution.TryAddReagent(solution, own, removed, out _);
    }

    private void Reject(EntityUid uid, FixedPoint2 amount)
    {
        _damageable.TryChangeDamage(
            uid,
            new DamageSpecifier(_prototype.Index(Poison), amount * PoisonPerUnit),
            interruptsDoAfters: false);

        if (TryComp<HeartRateComponent>(uid, out var heart))
            _heart.AdjustRate((uid, heart), RejectionRate, RejectionRateCap, null);

        var reaction = EnsureComp<BloodRejectionComponent>(uid);
        if (_timing.CurTime < reaction.NextPopup)
            return;

        reaction.NextPopup = _timing.CurTime + PopupInterval;
        _popup.PopupEntity(Loc.GetString("blood-rejection-self"), uid, uid, PopupType.MediumCaution);
        _popup.PopupEntity(
            Loc.GetString("blood-rejection-others", ("target", Identity.Entity(uid, EntityManager))),
            uid,
            Filter.PvsExcept(uid),
            true,
            PopupType.MediumCaution);
    }
}
