using Content.Goobstation.Common.Medical;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared._Shitmed.Body.Organ;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared.Body.Systems;

namespace Content.Goobstation.Shared.Medical.Injuries;

public sealed partial class DiagnosisSystem : EntitySystem
{
    [Dependency] private SharedBodySystem _body = default!;

    public const float LowBrainOxygen = 0.6f;

    private const int SlowRate = 55;
    private const int FastRate = 110;
    private const float ModerateStage = 0.35f;
    private const float SevereStage = 0.7f;

    [SubscribeLocalEvent]
    private void OnListenHeart(Entity<HeartRateComponent> ent, ref StethoscopeListenEvent args)
    {
        args.Sounds.Add(Loc.GetString($"stethoscope-heart-{GetPulseId(ent.Comp)}"));

        if (ent.Comp.Rhythm != HeartRhythm.Stopped && HasDamagedHeart(ent))
            args.Sounds.Add(Loc.GetString("stethoscope-heart-murmur"));

        if (ent.Comp.Rhythm == HeartRhythm.Steady && HasComp<WeakHeartComponent>(ent))
            args.Sounds.Add(Loc.GetString("stethoscope-heart-recovering"));
    }

    [SubscribeLocalEvent]
    private void OnListenLungs(Entity<LabouredBreathingComponent> ent, ref StethoscopeListenEvent args)
    {
        args.Sounds.Add(Loc.GetString($"stethoscope-lung-{GetStage(ent.Comp.Severity)}"));
    }

    private bool HasDamagedHeart(EntityUid body)
    {
        if (!_body.TryGetBodyOrganEntityComps<HeartComponent>(body, out var hearts))
            return false;

        foreach (var heart in hearts)
        {
            if (heart.Comp2.OrganSeverity != OrganSeverity.Normal)
                return true;
        }

        return false;
    }

    public static string GetStage(float severity)
    {
        return severity switch
        {
            < ModerateStage => "mild",
            < SevereStage => "moderate",
            _ => "severe",
        };
    }

    private static string GetPulseId(HeartRateComponent heart)
    {
        return heart.Rhythm switch
        {
            HeartRhythm.Stopped => "none",
            HeartRhythm.Racing => "racing",
            _ => heart.Rate switch
            {
                < SlowRate => "weak",
                > FastRate => "fast",
                _ => "steady",
            },
        };
    }
}
