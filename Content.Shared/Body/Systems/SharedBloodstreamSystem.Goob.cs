using Content.Goobstation.Common.Bloodstream;
using Content.Shared.FixedPoint;
using Content.Shared._Funkystation.WallStains;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;

namespace Content.Shared.Body.Systems;

public abstract partial class SharedBloodstreamSystem
{
    private const float WallSplatterMinDamage = 2f;
    private const float WallSplatterPerDamage = 0.15f;

    private void SplatterBloodOnWalls(Entity<BloodstreamComponent> ent, float damage, float rawDamage, EntityUid? origin)
    {
        var hitEv = new BleedingHitEvent(damage, rawDamage, origin);
        RaiseLocalEvent(ent, ref hitEv);

        if (damage < WallSplatterMinDamage
            || !SolutionContainer.ResolveSolution(ent.Owner, ent.Comp.BloodSolutionName, ref ent.Comp.BloodSolution, out var blood)
            || blood.Volume <= 0)
            return;

        var amount = FixedPoint2.Min(FixedPoint2.New(damage * WallSplatterPerDamage * ent.Comp.VolumeScale), blood.Volume);
        if (amount <= 0)
            return;

        var splatter = blood.Clone().SplitSolution(amount);
        RaiseSplashOnWall(Transform(ent.Owner).Coordinates, splatter);
    }

    private void OnAllSolutionsSpilled(EntityUid uid, Solution solution)
    {
        RaiseSplashOnWall(Transform(uid).Coordinates, solution.Clone());

        var burstEv = new BloodBurstEvent(solution.Volume.Float());
        RaiseLocalEvent(uid, ref burstEv);
    }

    private void RaiseSplashOnWall(Robust.Shared.Map.EntityCoordinates coordinates, Solution solution)
    {
        var ev = new SplashOnWallEvent(coordinates, solution);
        RaiseLocalEvent(ref ev);
    }

    public void SetBloodReagentData(Entity<BloodstreamComponent> ent, List<ReagentData> data)
    {
        ent.Comp.BloodReferenceSolution.SetReagentData(data);
        DirtyField(ent, ent.Comp, nameof(BloodstreamComponent.BloodReferenceSolution));
    }

    public bool SetVolumeScale(Entity<BloodstreamComponent?> ent, float scale)
    {
        if (scale <= 0f
            || !Resolve(ent, ref ent.Comp, false)
            || !SolutionContainer.ResolveSolution(ent.Owner, ent.Comp.BloodSolutionName, ref ent.Comp.BloodSolution, out var blood)
            || !SolutionContainer.ResolveSolution(ent.Owner, ent.Comp.BloodTemporarySolutionName, ref ent.Comp.TemporarySolution, out var reservoir))
            return false;

        var ratio = scale / ent.Comp.VolumeScale;
        if (MathHelper.CloseTo(ratio, 1f))
            return true;

        var reference = ent.Comp.BloodReferenceSolution;
        reference.ScaleSolution(ratio);
        reference.MaxVolume = reference.Volume;
        blood.MaxVolume = reference.Volume * ent.Comp.MaxVolumeModifier;
        reservoir.MaxVolume = ent.Comp.BleedPuddleThreshold * 4 * scale;
        ent.Comp.VolumeScale = scale;

        foreach (var (reagent, _) in reference)
        {
            var current = blood.GetTotalPrototypeQuantity(reagent.Prototype);
            var change = current * ratio - current;
            if (change > 0)
                blood.AddReagent(reagent, change);
            else if (change < 0)
                blood.RemoveReagent(reagent, -change, ignoreReagentData: true);
        }

        Dirty(ent.Comp.BloodSolution.Value);
        Dirty(ent.Comp.TemporarySolution.Value);
        DirtyField(ent, ent.Comp, nameof(BloodstreamComponent.BloodReferenceSolution));
        DirtyField(ent, ent.Comp, nameof(BloodstreamComponent.VolumeScale));
        return true;
    }

    public void ReduceConstantBleed(Entity<BloodstreamComponent> ent, float amount)
    {
        if (amount <= 0f || ent.Comp.BleedAmountNotFromWounds <= 0f)
            return;

        ent.Comp.BleedAmountNotFromWounds = MathF.Max(0f, ent.Comp.BleedAmountNotFromWounds - amount);
        TryModifyBleedAmount(ent.AsNullable(), 0f);
    }

    public bool IsBloodReagent(Entity<BloodstreamComponent> ent, string prototype)
    {
        return ent.Comp.BloodReferenceSolution.ContainsPrototype(prototype);
    }
}
