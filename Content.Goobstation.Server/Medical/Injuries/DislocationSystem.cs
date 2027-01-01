using System.Linq;
using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared.Body.Part;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Wieldable;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class DislocationSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private HandTreatmentSystem _hand = default!;
    [Dependency] private InjurySystem _injury = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedWieldableSystem _wieldable = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    private static readonly ProtoId<TraumaTypePrototype> Dislocation = "Dislocation";
    private static readonly SoundSpecifier PopSound = new SoundCollectionSpecifier("BoneGone");
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);
    private const float InducedPain = 15f;

    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var bodies = new List<EntityUid>();
        var query = EntityQueryEnumerator<DislocatedLimbsComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            bodies.Add(uid);
        }

        foreach (var body in bodies)
        {
            Refresh(body, null);
        }
    }

    [SubscribeLocalEvent]
    private void OnInduced(Entity<LimbDislocationComponent> ent, ref TraumaInducedEvent args)
    {
        if (!_injury.TryGetPart(args.Trauma.Comp, out var part, out var body))
            return;

        Refresh(body, null);
        _injury.CausePain(body, part.Value, InducedPain);
        _audio.PlayPvs(PopSound, body, AudioParams.Default.WithVolume(-4f));
        _popup.PopupEntity(
            Loc.GetString("dislocation-induced", ("part", _hand.PartName(part.Value.Comp))),
            body,
            body,
            PopupType.LargeCaution);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<LimbDislocationComponent> ent, ref TraumaBeingRemovedEvent args)
    {
        if (_injury.TryGetPart(args.Trauma.Comp, out _, out var body))
            Refresh(body, ent);
    }

    private void DropDisabledHands(EntityUid body)
    {
        if (!TryComp<DislocatedLimbsComponent>(body, out var limbs) || !TryComp<HandsComponent>(body, out var hands))
            return;

        _wieldable.UnwieldAll((body, hands), true);

        foreach (var id in _hands.EnumerateHands((body, hands)).ToArray())
        {
            if (_hands.TryGetHand((body, hands), id, out var hand)
                && DislocatedLimbsSystem.IsDisabled(limbs, hand.Value.Location))
                _hands.TryDrop((body, hands), id, checkActionBlocker: false);
        }
    }

    private void Refresh(EntityUid body, EntityUid? removed)
    {
        if (TerminatingOrDeleted(body))
            return;

        var left = false;
        var right = false;
        var legs = 0;

        if (_trauma.TryGetBodyTraumas(body, out var traumas, Dislocation))
        {
            foreach (var trauma in traumas)
            {
                if (trauma.Owner == removed || !_injury.TryGetPart(trauma.Comp, out var part, out _))
                    continue;

                if (part.Value.Comp.PartType == BodyPartType.Leg)
                    legs++;
                else if (part.Value.Comp.Symmetry == BodyPartSymmetry.Left)
                    left = true;
                else
                    right = true;
            }
        }

        if (!left && !right && legs == 0)
        {
            if (RemComp<DislocatedLimbsComponent>(body))
                _speed.RefreshMovementSpeedModifiers(body);
            return;
        }

        var comp = EnsureComp<DislocatedLimbsComponent>(body);
        if (comp.LeftArm == left && comp.RightArm == right && comp.Legs == legs)
            return;

        var wentLimp = left && !comp.LeftArm || right && !comp.RightArm;
        comp.LeftArm = left;
        comp.RightArm = right;
        comp.Legs = legs;
        Dirty(body, comp);
        _speed.RefreshMovementSpeedModifiers(body);

        if (wentLimp)
            DropDisabledHands(body);
    }
}
