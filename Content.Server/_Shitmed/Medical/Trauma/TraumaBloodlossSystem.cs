using Content.Server._Shitmed.Medical.Tourniquet;
using Content.Server.Body.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server._Shitmed.Medical.Trauma;

public sealed partial class TraumaBloodlossSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    private const string TourniquetContainerId = "Tourniquet";
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private readonly Dictionary<EntityUid, float> _totals = new();
    private readonly List<EntityUid> _stopped = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        CollectTotals();

        foreach (var body in _totals.Keys)
        {
            EnsureComp<ConstantBleedComponent>(body);
        }

        _stopped.Clear();
        var query = EntityQueryEnumerator<ConstantBleedComponent, BloodstreamComponent>();
        while (query.MoveNext(out var uid, out var bleed, out var bloodstream))
        {
            var amount = _totals.GetValueOrDefault(uid);
            if (amount < bleed.Amount)
                _blood.ReduceConstantBleed((uid, bloodstream), bleed.Amount - amount);

            bleed.Amount = amount;
            if (amount <= 0f)
            {
                _stopped.Add(uid);
                continue;
            }

            var deficit = amount - bloodstream.BleedAmountNotFromWounds;
            if (deficit > 0)
                _blood.TryModifyBleedAmount((uid, bloodstream), deficit);
        }

        foreach (var uid in _stopped)
        {
            RemComp<ConstantBleedComponent>(uid);
        }
    }

    private void CollectTotals()
    {
        _totals.Clear();
        var query = EntityQueryEnumerator<TraumaBloodlossComponent, TraumaComponent>();
        while (query.MoveNext(out _, out var bloodloss, out var trauma))
        {
            if (_timing.CurTime < bloodloss.SuppressedUntil
                || trauma.HoldingWoundable is not { } woundable
                || !TryComp<BodyPartComponent>(woundable, out var part)
                || part.Body is not { } body
                || TerminatingOrDeleted(body)
                || IsTourniqueted(body, woundable))
                continue;

            _totals[body] = _totals.GetValueOrDefault(body) + bloodloss.Amount;
        }
    }

    private bool IsTourniqueted(EntityUid body, EntityUid part)
    {
        if (!_container.TryGetContainer(body, TourniquetContainerId, out var container))
            return false;

        foreach (var item in container.ContainedEntities)
        {
            if (!TryComp<TourniquetComponent>(item, out var tourniquet) || tourniquet.BodyPartTorniqueted is not { } tied)
                continue;

            EntityUid? current = part;
            while (current is { } uid)
            {
                if (uid == tied)
                    return true;

                current = _body.GetParentPartOrNull(uid);
            }
        }

        return false;
    }
}
