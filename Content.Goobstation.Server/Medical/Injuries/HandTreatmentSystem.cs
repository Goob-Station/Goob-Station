using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class HandTreatmentSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private InjurySystem _injury = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    private static readonly TimeSpan PressureMargin = TimeSpan.FromSeconds(1.5);

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<BodyComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess
            || !args.CanInteract
            || args.Hands == null
            || !_trauma.TryGetBodyTraumas(ent, out var traumas, bodyComp: ent.Comp))
            return;

        var user = args.User;
        foreach (var trauma in traumas)
        {
            if (!TryComp<HandTreatableTraumaComponent>(trauma, out var treatable)
                || !_injury.TryGetPart(trauma.Comp, out var part, out _))
                continue;

            var treated = trauma;
            args.Verbs.Add(new InteractionVerb
            {
                Text = Loc.GetString(treatable.Verb, ("part", PartName(part.Value.Comp))),
                Act = () => StartTreatment(ent, user, (treated.Owner, treated.Comp, treatable)),
                Priority = 3,
            });
        }
    }

    private void StartTreatment(EntityUid body, EntityUid user, Entity<TraumaComponent, HandTreatableTraumaComponent> trauma)
    {
        if (TerminatingOrDeleted(trauma) || !_injury.TryGetPart(trauma.Comp1, out var part, out _))
            return;

        var self = body == user;
        var doAfter = new DoAfterArgs(
            EntityManager,
            user,
            self ? trauma.Comp2.SelfDelay : trauma.Comp2.Delay,
            new HandTreatTraumaDoAfterEvent(GetNetEntity(trauma.Owner)),
            body,
            body)
        {
            BreakOnMove = true,
            BreakOnDamage = !trauma.Comp2.HoldsPressure,
            NeedHand = true,
            BlockDuplicate = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        if (trauma.Comp2.HoldsPressure)
            HoldPressure(trauma.Owner, trauma.Comp2, self);

        _popup.PopupEntity(
            Loc.GetString(trauma.Comp2.StartPopup,
                ("user", Identity.Entity(user, EntityManager)),
                ("target", Identity.Entity(body, EntityManager)),
                ("part", PartName(part.Value.Comp))),
            body,
            PopupType.Medium);
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<BodyComponent> ent, ref HandTreatTraumaDoAfterEvent args)
    {
        if (args.Cancelled
            || args.Handled
            || !TryGetEntity(args.Trauma, out var uid)
            || !TryComp<HandTreatableTraumaComponent>(uid, out var treatable)
            || !TryComp<TraumaComponent>(uid, out var trauma)
            || !_injury.TryGetPart(trauma, out var part, out var body)
            || body != ent.Owner)
            return;

        args.Handled = true;
        var self = args.User == ent.Owner;

        if (treatable.HoldsPressure)
        {
            HoldPressure(uid.Value, treatable, self);
            args.Repeat = true;
            return;
        }

        _injury.CausePain(ent, part.Value, treatable.Pain);
        _audio.PlayPvs(treatable.Sound, ent);

        if (self && _random.Prob(treatable.SelfFailChance))
        {
            Popup(ent, treatable.FailPopup, part.Value.Comp);
            return;
        }

        _trauma.RemoveTrauma((uid.Value, trauma));
        Popup(ent, treatable.SuccessPopup, part.Value.Comp);
    }

    private void HoldPressure(EntityUid trauma, HandTreatableTraumaComponent treatable, bool self)
    {
        if (TryComp<TraumaBloodlossComponent>(trauma, out var bloodloss))
            bloodloss.SuppressedUntil = _timing.CurTime + (self ? treatable.SelfDelay : treatable.Delay) + PressureMargin;
    }

    private void Popup(EntityUid body, LocId? message, BodyPartComponent part)
    {
        if (message is not { } key)
            return;

        _popup.PopupEntity(
            Loc.GetString(key, ("target", Identity.Entity(body, EntityManager)), ("part", PartName(part))),
            body,
            PopupType.Medium);
    }

    public string PartName(BodyPartComponent part)
    {
        return Loc.GetString("injury-part",
            ("symmetry", part.Symmetry.ToString()),
            ("type", part.PartType.ToString().ToLowerInvariant()));
    }
}
