using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body.Part;

namespace Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;

public partial class TraumaSystem
{
    private const float SplintPenaltyMultiplier = 0.5f;
    private const float SplintedFootPenalty = 0.8f;

    public bool SetSplinted(Entity<BoneComponent?> bone, bool splinted, bool cast = false)
    {
        if (!Resolve(bone, ref bone.Comp, false)
            || bone.Comp.Splinted == splinted && bone.Comp.Cast == cast)
            return false;

        bone.Comp.Splinted = splinted;
        bone.Comp.Cast = cast;
        Dirty(bone);

        if (!TryComp(bone.Comp.BoneWoundable, out BodyPartComponent? part) || part.Body is not { } body)
            return true;

        if (part.PartType is BodyPartType.Leg or BodyPartType.Foot)
            ProcessLegsState(body);

        var ev = new LimbDressingChangedEvent(body);
        RaiseLocalEvent(ref ev);

        return true;
    }

    private static float SplintedLegDivisor(BoneSeverity severity)
    {
        return severity switch
        {
            BoneSeverity.Damaged => 1.3f,
            BoneSeverity.Cracked => 1.5f,
            BoneSeverity.Broken => 1.8f,
            _ => 1f,
        };
    }
}
