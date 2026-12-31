using Content.Goobstation.Shared.Cooking;
using Content.Goobstation.Shared.Cooking.Components;
using Content.Goobstation.Shared.Cooking.Prototypes;
using Content.Shared.Audio;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Jittering;
using Content.Shared.Nutrition.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Cooking;

public sealed partial class CookingApplianceSystem : SharedCookingApplianceSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MealRecipeSystem _recipes = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private MetaDataSystem _metaData = default!;

    [Dependency] private EntityQuery<AmbientSoundComponent> _ambientQuery;

    [Dependency] private EntityQuery<CookingProgressComponent> _progressQuery;
    [Dependency] private EntityQuery<EdibleComponent> _edibleQuery;

    private readonly List<EntityUid> _cooking = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<CookingApplianceComponent>();
        while (query.MoveNext(out var uid, out var appliance))
        {
            if (now < appliance.NextUpdate)
                continue;

            appliance.NextUpdate = now + appliance.UpdateInterval;
            var ent = (uid, appliance);

            _cooking.Clear();
            if (IsActive(ent))
            {
                _cooking.AddRange(GetItems(ent));
                Appearance.SetData(uid, CookingApplianceVisuals.State, _cooking.Count > 0 ? CookingApplianceState.Cooking : CookingApplianceState.On);
            }
            else
            {
                Appearance.SetData(uid, CookingApplianceVisuals.State, CookingApplianceState.Off);
            }

            SetCooking(ent, _cooking.Count > 0);
            if (_cooking.Count == 0)
            {
                if (appliance.AutoOff)
                    SetEnabled(ent, false);

                continue;
            }

            var tick = new CookingApplianceTickEvent(appliance.UpdateInterval, _cooking.Count);
            RaiseLocalEvent(uid, ref tick);

            var step = appliance.UpdateInterval * appliance.SpeedMultiplier;
            var progressed = false;
            foreach (var item in _cooking)
            {
                if (TerminatingOrDeleted(item))
                    continue;

                if (!TryGetProgress(ent, item, out var progress))
                {
                    if (appliance.GrillUncookable && _edibleQuery.TryComp(item, out var edible))
                    {
                        Grill(ent, (item, edible), step);
                        progressed = true;
                    }

                    continue;
                }

                progressed = true;
                progress.Comp.Elapsed += step;
                Dirty(progress);

                if (progress.Comp.Elapsed >= progress.Comp.Required)
                    Finish(ent, item, progress.Comp);
            }

            if (appliance.AutoOff && !progressed)
                SetEnabled(ent, false);
        }
    }

    private void SetCooking(Entity<CookingApplianceComponent> ent, bool cooking)
    {
        if (ent.Comp.Cooking == cooking)
            return;

        ent.Comp.Cooking = cooking;
        Dirty(ent);

        if (_ambientQuery.TryComp(ent, out var ambient))
            _ambient.SetAmbience(ent, cooking, ambient);

        if (!ent.Comp.ShakeWhileCooking)
            return;

        if (cooking)
            _jitter.AddJitter(ent, -10, 100);
        else
            RemComp<JitteringComponent>(ent);
    }

    private bool TryGetProgress(Entity<CookingApplianceComponent> ent, EntityUid item, out Entity<CookingProgressComponent> progress)
    {
        progress = default;
        if (_progressQuery.TryComp(item, out var existing) && existing.Method == ent.Comp.Method)
        {
            progress = (item, existing);
            return true;
        }

        TimeSpan required;
        ProtoId<MealRecipePrototype>? recipeId = null;
        if (_recipes.TryGetItemRecipe(ent.Comp.Method, item, out var recipe))
        {
            required = recipe.Time;
            recipeId = recipe.ID;
        }
        else if (ent.Comp.BurnUncookable && _edibleQuery.HasComp(item) && MetaData(item).EntityPrototype?.ID != ent.Comp.BurntResult.Id)
        {
            required = ent.Comp.BurnTime;
        }
        else
        {
            return false;
        }

        var comp = EnsureComp<CookingProgressComponent>(item);
        comp.Method = ent.Comp.Method;
        comp.Recipe = recipeId;
        comp.Elapsed = TimeSpan.Zero;
        comp.Required = required;
        Dirty(item, comp);
        progress = (item, comp);
        return true;
    }

    private void Grill(Entity<CookingApplianceComponent> ent, Entity<EdibleComponent> item, TimeSpan step)
    {
        if (_solution.TryGetSolution(item.Owner, item.Comp.Solution, out var soln, out _))
            _solution.TryAddReagent(soln.Value, ent.Comp.GrillReagent, ent.Comp.GrillReagentPerSecond * (float) step.TotalSeconds);

        var grilled = EnsureComp<GrilledComponent>(item);
        var meta = MetaData(item);
        grilled.BaseName ??= meta.EntityName;
        grilled.BaseDescription ??= meta.EntityDescription;
        grilled.Elapsed += step;

        var stage = 0;
        while (stage < grilled.StageTimes.Count && grilled.Elapsed >= grilled.StageTimes[stage])
            stage++;

        if (stage == grilled.Stage)
            return;

        grilled.Stage = stage;
        Dirty(item, grilled);

        _metaData.SetEntityName(item, Loc.GetString($"grilled-food-name-{stage}", ("name", grilled.BaseName)), meta);
        _metaData.SetEntityDescription(item, Loc.GetString($"grilled-food-desc-{stage}", ("name", grilled.BaseName), ("desc", grilled.BaseDescription)), meta);
    }

    private void Finish(Entity<CookingApplianceComponent> ent, EntityUid item, CookingProgressComponent progress)
    {
        MealRecipePrototype? recipe = null;
        if (progress.Recipe is { } recipeId)
            ProtoMan.Resolve(recipeId, out recipe);

        if (recipe != null && recipe.Result == null)
        {
            RemComp<CookingProgressComponent>(item);
            return;
        }

        var resultProto = recipe?.Result ?? ent.Comp.BurntResult;
        foreach (var result in _recipes.ReplaceItem(item, resultProto, recipe?.Count ?? 1))
        {
            if (recipe != null)
                _recipes.ApplyQuality(result, recipe);

            var ev = new ApplianceItemCookedEvent(item, result, recipe?.ID);
            RaiseLocalEvent(ent, ref ev);

            if (ent.Comp.EjectResults && Container.TryGetContainingContainer(result, out var container))
                Container.Remove(result, container);
        }

        CookingAudio.PlayReplacing(ref ent.Comp.CookedStream, recipe != null ? ent.Comp.CookedSound : ent.Comp.BurntSound, ent);
    }
}
