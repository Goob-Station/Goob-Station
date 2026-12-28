using Content.Goobstation.Server.Contamination;
using Content.Goobstation.Shared.Contamination;
using Content.Goobstation.Shared.Disease;
using Content.Goobstation.Shared.Disease.Systems;
using Content.Shared.Body.Organ;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Placeable;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Cooking;

public sealed partial class FoodGermSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ContaminationSystem _contamination = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private OpenableSystem _openable = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDiseaseSystem _disease = default!;

    [Dependency] private EntityQuery<PlaceableSurfaceComponent> _surfaceQuery;
    [Dependency] private EntityQuery<FoodMoldComponent> _moldQuery;
    [Dependency] private EntityQuery<OrganComponent> _organQuery;

    public static readonly EntProtoId FoodPoisoning = "DiseaseFoodPoisoning";
    public static readonly EntProtoId MoldResult = "FoodMoldyMess";
    public static readonly ProtoId<DiseaseSpreadPrototype> IngestionSpread = "Ingestion";

    private static readonly TimeSpan GermDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MoldDelay = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private const float FloorGerms = 40f;
    private const float SafeGerms = 15f;
    private const float PoisoningChancePerGerm = 0.008f;

    private readonly HashSet<EntityUid> _surfaces = new();
    private TimeSpan _nextUpdate;

    [SubscribeLocalEvent]
    private void OnParentChanged(Entity<EdibleComponent> ent, ref EntParentChangedMessage args)
    {
        if (ent.Comp.Edible != IngestionSystem.Food || MetaData(ent).EntityLifeStage < EntityLifeStage.MapInitialized)
            return;

        var xform = args.Transform;
        var onFloor = !_container.IsEntityInContainer(ent)
                      && (xform.ParentUid == xform.GridUid || xform.ParentUid == xform.MapUid);

        if (!onFloor)
        {
            RemCompDeferred<FoodFloorExposureComponent>(ent);
            return;
        }

        var exposure = EnsureComp<FoodFloorExposureComponent>(ent);
        exposure.Since = _timing.CurTime;
        exposure.Exposed = false;
    }

    [SubscribeLocalEvent]
    private void OnIngested(Entity<ContaminationComponent> ent, ref IngestedEvent args)
    {
        var germs = ent.Comp.Germs;
        if (germs <= SafeGerms)
            return;

        var chance = Math.Clamp((germs - SafeGerms) * PoisoningChancePerGerm, 0f, 1f);
        if (_random.Prob(chance))
            _disease.DoInfectionAttempt(args.Target, FoodPoisoning, germs / ContaminationSystem.MaxGerms, 1f, IngestionSpread);

        _contamination.TryInfectFrom(args.Target, ent.Comp.Strains, chance, IngestionSpread);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextUpdate)
            return;

        _nextUpdate = now + Interval;
        var query = EntityQueryEnumerator<FoodFloorExposureComponent>();
        while (query.MoveNext(out var uid, out var exposure))
        {
            var elapsed = now - exposure.Since;
            if (!exposure.Exposed)
            {
                if (elapsed < GermDelay)
                    continue;

                if (IsProtected(uid))
                {
                    RemCompDeferred<FoodFloorExposureComponent>(uid);
                    continue;
                }

                exposure.Exposed = true;
                _contamination.Contaminate(uid, FloorGerms);
                if (!CanMold(uid))
                    RemCompDeferred<FoodFloorExposureComponent>(uid);

                continue;
            }

            if (elapsed < MoldDelay)
                continue;

            RemCompDeferred<FoodFloorExposureComponent>(uid);
            var mold = SpawnAtPosition(MoldResult, Transform(uid).Coordinates);
            _contamination.Contaminate(mold, ContaminationSystem.MaxGerms);
            QueueDel(uid);
        }
    }

    private bool CanMold(EntityUid uid)
    {
        return _moldQuery.TryComp(uid, out var mold) && mold.Enabled && !_organQuery.HasComp(uid);
    }

    private bool IsProtected(EntityUid food)
    {
        if (_openable.IsClosed(food))
            return true;

        _surfaces.Clear();
        _lookup.GetEntitiesIntersecting(food, _surfaces, LookupFlags.Static);
        foreach (var other in _surfaces)
        {
            if (_surfaceQuery.HasComp(other))
                return true;
        }

        return false;
    }
}
