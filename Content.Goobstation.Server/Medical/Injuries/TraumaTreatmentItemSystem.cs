using System.Diagnostics.CodeAnalysis;
using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class TraumaTreatmentItemSystem : EntitySystem
{
    [Dependency] private HandTreatmentSystem _hand = default!;
    [Dependency] private InjurySystem _injury = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<TraumaTreatmentItemComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<BodyComponent>(target))
            return;

        args.Handled = true;
        TryStart(ent, args.User, target);
    }

    [SubscribeLocalEvent]
    private void OnUseInHand(Entity<TraumaTreatmentItemComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !HasComp<BodyComponent>(args.User))
            return;

        args.Handled = true;
        TryStart(ent, args.User, args.User);
    }

    private void TryStart(Entity<TraumaTreatmentItemComponent> ent, EntityUid user, EntityUid target)
    {
        if (!TryFindTrauma(ent.Comp, user, target, out _, out var part))
        {
            _popup.PopupEntity(Loc.GetString(ent.Comp.NothingPopup, ("target", Identity.Entity(target, EntityManager))), target, user);
            return;
        }

        var delay = user == target ? ent.Comp.Delay * ent.Comp.SelfDelayMultiplier : ent.Comp.Delay;
        var doAfter = new DoAfterArgs(EntityManager, user, delay, new TraumaTreatmentItemDoAfterEvent(), ent, target, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            BreakOnWeightlessMove = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        _audio.PlayPvs(ent.Comp.StartSound, target);
        _popup.PopupEntity(
            Loc.GetString(ent.Comp.StartPopup,
                ("user", Identity.Entity(user, EntityManager)),
                ("target", Identity.Entity(target, EntityManager)),
                ("part", _hand.PartName(part.Value.Comp))),
            target,
            PopupType.Medium);
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<TraumaTreatmentItemComponent> ent, ref TraumaTreatmentItemDoAfterEvent args)
    {
        if (args.Cancelled
            || args.Handled
            || args.Target is not { } target
            || !TryFindTrauma(ent.Comp, args.User, target, out var trauma, out var part))
            return;

        args.Handled = true;
        if (ent.Comp.RemovesTrauma)
            _trauma.RemoveTrauma(trauma.Value);
        else if (TryComp<BoneComponent>(trauma.Value.Comp.TraumaTarget, out var bone))
            _trauma.SetSplinted((trauma.Value.Comp.TraumaTarget.Value, bone), true, ent.Comp.Cast);
        else
            EnsureComp<StabilizedTraumaComponent>(trauma.Value);

        _injury.CausePain(target, part.Value, ent.Comp.Pain);

        _audio.PlayPvs(ent.Comp.EndSound, target);
        _popup.PopupEntity(
            Loc.GetString(ent.Comp.SuccessPopup,
                ("target", Identity.Entity(target, EntityManager)),
                ("part", _hand.PartName(part.Value.Comp))),
            target,
            PopupType.Medium);

        if (ent.Comp.Consumed)
            QueueDel(ent);
    }

    private bool TryFindTrauma(
        TraumaTreatmentItemComponent item,
        EntityUid user,
        EntityUid target,
        [NotNullWhen(true)] out Entity<TraumaComponent>? trauma,
        [NotNullWhen(true)] out Entity<BodyPartComponent>? part)
    {
        trauma = null;
        part = null;
        if (!_trauma.TryGetBodyTraumas(target, out var traumas, item.TraumaType))
            return false;

        var aimed = TryComp<TargetingComponent>(user, out var targeting)
            ? _body.ConvertTargetBodyPart(targeting.Target)
            : (BodyPartType.Other, BodyPartSymmetry.None);

        foreach (var candidate in traumas)
        {
            if (!CanTreat(item, candidate)
                || !_injury.TryGetPart(candidate.Comp, out var found, out _)
                || item.AllowedParts.Count > 0 && !item.AllowedParts.Contains(found.Value.Comp.PartType))
                continue;

            trauma ??= candidate;
            part ??= found;

            if ((found.Value.Comp.PartType, found.Value.Comp.Symmetry) != aimed)
                continue;

            trauma = candidate;
            part = found;
            break;
        }

        return trauma != null && part != null;
    }

    private bool CanTreat(TraumaTreatmentItemComponent item, Entity<TraumaComponent> trauma)
    {
        if (item.RemovesTrauma)
            return true;

        if (TryComp<BoneComponent>(trauma.Comp.TraumaTarget, out var bone))
            return bone.BoneIntegrity < bone.IntegrityCap && (item.Cast ? !bone.Cast : !bone.Splinted);

        return !HasComp<StabilizedTraumaComponent>(trauma);
    }
}
