using System.Linq;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared._Shitmed.Medical.HealthAnalyzer;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared.Body.Part;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Medical;

public sealed partial class HealthAnalyzerSystem
{
    [Dependency] private IPrototypeManager _prototype = default!;

    private bool HideAdvancedTraumas(Dictionary<NetEntity, List<WoundableTraumaData>> traumas)
    {
        var hidden = 0;
        foreach (var list in traumas.Values)
        {
            hidden += list.RemoveAll(trauma =>
                _prototype.TryIndex<TraumaTypePrototype>(trauma.TraumaType, out var proto) && proto.AdvancedScanOnly);
        }

        return hidden > 0;
    }

    private bool HasAbnormalVitals(EntityUid target)
    {
        if (CompOrNull<MobStateComponent>(target)?.CurrentState == MobState.Dead)
            return false;

        return TryComp<HeartRateComponent>(target, out var heart) && heart.Rhythm != HeartRhythm.Steady
            || TryComp<BrainOxygenComponent>(target, out var brain) && brain.Level < DiagnosisSystem.LowBrainOxygen;
    }

    private static void HideOrganIntegrity(Dictionary<NetEntity, OrganTraumaData> organs)
    {
        foreach (var (organ, data) in organs.ToArray())
        {
            organs[organ] = new OrganTraumaData(FixedPoint2.Zero, data.IntegrityCap, data.Severity, new());
        }
    }

    private string? GetInjuryStage(EntityUid trauma, EntityUid part)
    {
        if (CompOrNull<BodyPartComponent>(part)?.Body is not { } body)
            return null;

        if (HasComp<ConcussionTraumaComponent>(trauma) && TryComp<ConcussedComponent>(body, out var concussed))
            return DiagnosisSystem.GetStage(concussed.Level / ConcussedComponent.MaxLevel);

        if (HasComp<CollapsedLungComponent>(trauma) && TryComp<LabouredBreathingComponent>(body, out var breathing))
            return DiagnosisSystem.GetStage(breathing.Severity);

        return null;
    }
}
