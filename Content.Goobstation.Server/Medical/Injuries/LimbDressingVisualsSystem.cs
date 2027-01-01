using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared._Shitmed.Medical.Surgery.Bandages;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Humanoid;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class LimbDressingVisualsSystem : EntitySystem
{
    [Dependency] private SharedBodySystem _body = default!;

    private readonly HashSet<EntityUid> _changed = new();

    [SubscribeLocalEvent]
    private void OnDressingChanged(ref LimbDressingChangedEvent args)
    {
        _changed.Add(args.Body);
    }

    [SubscribeLocalEvent]
    private void OnPartAdded(Entity<WoundableComponent> ent, ref BodyPartAddedEvent args)
    {
        if (args.Part.Comp.Body is { } body)
            _changed.Add(body);
    }

    [SubscribeLocalEvent]
    private void OnPartRemoved(Entity<WoundableComponent> ent, ref BodyPartRemovedEvent args)
    {
        if (args.Part.Comp.Body is { } body)
            _changed.Add(body);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_changed.Count == 0)
            return;

        foreach (var body in _changed)
        {
            if (!TerminatingOrDeleted(body) && HasComp<HumanoidAppearanceComponent>(body))
                Refresh(body);
        }

        _changed.Clear();
    }

    private void Refresh(EntityUid body)
    {
        var dressings = new Dictionary<HumanoidVisualLayers, LimbDressing>();
        foreach (var (partUid, part) in _body.GetBodyChildren(body))
        {
            if (part.ToHumanoidLayers() is not { } layer)
                continue;

            var dressing = GetDressing(partUid);
            if (dressing != LimbDressing.None)
                dressings[layer] = dressing;
        }

        if (dressings.Count == 0)
        {
            RemComp<LimbDressingVisualsComponent>(body);
            return;
        }

        var visuals = EnsureComp<LimbDressingVisualsComponent>(body);
        visuals.Dressings = dressings;
        Dirty(body, visuals);
    }

    private LimbDressing GetDressing(EntityUid part)
    {
        var dressing = LimbDressing.None;
        if (TryComp<WoundableComponent>(part, out var woundable)
            && woundable.Bone.ContainedEntities.Count > 0
            && TryComp<BoneComponent>(woundable.Bone.ContainedEntities[0], out var bone)
            && bone.Splinted)
        {
            if (bone.Cast)
                return LimbDressing.Cast;

            dressing |= LimbDressing.Splint;
        }

        if (TryComp<BandagedLimbComponent>(part, out var bandaged))
            dressing |= bandaged.Bloody ? LimbDressing.BloodyGauze : LimbDressing.Gauze;

        return dressing;
    }
}
