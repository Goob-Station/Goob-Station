using Content.Goobstation.Common.Medical;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Gravity;
using Content.Shared.IdentityManagement;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Heart;

public sealed partial class DragBleedSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StandingStateSystem _standing = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan PopupInterval = TimeSpan.FromSeconds(12);

    private const float BasePerTile = 0.3f;
    private const float PerTilePerBleed = 0.25f;
    private const float MaxTilesPerUpdate = 5f;

    private readonly List<Entity<BloodstreamComponent, TransformComponent>> _bleeding = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _bleeding.Clear();
        var query = EntityQueryEnumerator<BloodstreamComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var blood, out var xform))
        {
            if (blood.BleedAmount > 0f)
                _bleeding.Add((uid, blood, xform));
        }

        foreach (var ent in _bleeding)
        {
            UpdateBleeding(ent, ent.Comp1, ent.Comp2);
        }
    }

    private void UpdateBleeding(EntityUid uid, BloodstreamComponent blood, TransformComponent xform)
    {
        var puller = CompOrNull<PullableComponent>(uid)?.Puller;
        if (puller == null && !HasComp<SoftCritComponent>(uid)
            || !_standing.IsDown(uid)
            || CompOrNull<BuckleComponent>(uid)?.Buckled == true
            || _gravity.IsWeightless(uid))
        {
            RemComp<DragBleedComponent>(uid);
            return;
        }

        if (!TryComp<DragBleedComponent>(uid, out var drag))
        {
            AddComp<DragBleedComponent>(uid).LastPosition = xform.Coordinates;
            return;
        }

        var last = drag.LastPosition;
        drag.LastPosition = xform.Coordinates;
        if (last.EntityId != xform.Coordinates.EntityId)
            return;

        var tiles = MathF.Min((xform.Coordinates.Position - last.Position).Length(), MaxTilesPerUpdate);
        if (tiles <= 0.05f)
            return;

        _bloodstream.TryBleedOut((uid, blood), tiles * (BasePerTile + PerTilePerBleed * blood.BleedAmount));
        PopupTrail(uid, drag, puller);
    }

    private void PopupTrail(EntityUid uid, DragBleedComponent drag, EntityUid? puller)
    {
        if (_timing.CurTime < drag.NextPopup)
            return;

        drag.NextPopup = _timing.CurTime + PopupInterval;

        if (puller is { } dragger)
            _popup.PopupEntity(Loc.GetString("drag-bleed-puller", ("target", Identity.Entity(uid, EntityManager))), uid, dragger, PopupType.SmallCaution);
        else
            _popup.PopupEntity(Loc.GetString("drag-bleed-crawling"), uid, uid, PopupType.SmallCaution);
    }
}
