using Content.Goobstation.Common.Emoting;
using Content.Shared._DV.Carrying;
using Content.Shared.ActionBlocker;
using Content.Shared.Alert;
using Content.Shared.Chat;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.Emoting.Duo;

public sealed partial class DuoEmoteSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private CarryingSystem _carrying = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedChatSystem _chat = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly SpriteSpecifier GroupIcon =
        new SpriteSpecifier.Rsi(new ResPath("/Textures/_Goobstation/Interface/Emotes/emote_menu.rsi"), "duo");

    private const float BreakRangeBonus = 1f;

    private readonly List<Entity<DuoEmoteOfferingComponent>> _toUpdate = new();

    [SubscribeLocalEvent]
    private void OnGetInteractions(Entity<MobStateComponent> ent, ref GetEmoteInteractionsEvent args)
    {
        var user = args.User;
        var target = ent.Owner;
        if (user == target || !HasComp<MobStateComponent>(user))
            return;

        if (TryComp<DuoEmoteOfferingComponent>(target, out var incoming)
            && incoming.Target == user
            && _proto.Resolve(incoming.Emote, out var incomingProto))
        {
            AddAcceptInteractions(user, target, incomingProto, args);
        }

        foreach (var proto in _proto.EnumeratePrototypes<DuoEmotePrototype>())
        {
            if (incoming?.Target == user && incoming.Emote == proto.ID)
                continue;

            AddOfferInteractions(user, target, proto, args);
        }
    }

    private void AddAcceptInteractions(EntityUid user, EntityUid offerer, DuoEmotePrototype proto, GetEmoteInteractionsEvent args)
    {
        var item = CompOrNull<DuoEmoteOfferingComponent>(offerer)?.Item;
        var name = Loc.GetString(proto.AcceptName,
            ("target", Identity.Entity(offerer, EntityManager)),
            ("item", item ?? EntityUid.Invalid));
        if (proto.Choices.Count == 0)
        {
            args.Interactions.Add(new EmoteInteraction
            {
                Id = $"duo-accept:{proto.ID}",
                Name = name,
                Icon = proto.Icon,
                IconEntity = item,
                Priority = 100,
                Act = () => TryAccept(user, offerer, null),
            });
            return;
        }

        foreach (var choice in proto.Choices)
        {
            var choiceId = choice.Id;
            args.Interactions.Add(new EmoteInteraction
            {
                Id = $"duo-accept:{proto.ID}:{choice.Id}",
                Name = Loc.GetString(choice.Name),
                Icon = choice.Icon,
                Group = name,
                GroupIcon = proto.Icon,
                Priority = 100,
                Act = () => TryAccept(user, offerer, choiceId),
            });
        }
    }

    private void AddOfferInteractions(EntityUid user, EntityUid target, DuoEmotePrototype proto, GetEmoteInteractionsEvent args)
    {
        if (!_mobState.IsAlive(target) || !CanParticipate(user, proto, !proto.GiveItem))
            return;

        if ((proto.FreeHands > 0 || proto.GiveItem) && !HasComp<HandsComponent>(target))
            return;

        EntityUid? item = null;
        if (proto.GiveItem && (item = GetOfferableItem(user)) == null)
            return;

        if (proto.Piggyback is { } piggyback && !HasComp<CarriableComponent>(piggyback.OffererRides ? user : target))
            return;

        var protoId = proto.ID;
        var name = Loc.GetString(proto.Name, ("item", item ?? EntityUid.Invalid));
        if (proto.Choices.Count == 0)
        {
            args.Interactions.Add(new EmoteInteraction
            {
                Id = $"duo:{proto.ID}",
                Name = name,
                Icon = proto.Icon,
                IconEntity = item,
                Group = proto.Grouped ? Loc.GetString("duo-emote-group") : null,
                GroupIcon = proto.Grouped ? GroupIcon : null,
                Priority = proto.Priority,
                Act = () => TryOffer(user, target, protoId, null),
            });
            return;
        }

        foreach (var choice in proto.Choices)
        {
            var choiceId = choice.Id;
            args.Interactions.Add(new EmoteInteraction
            {
                Id = $"duo:{proto.ID}:{choice.Id}",
                Name = Loc.GetString(choice.Name),
                Icon = choice.Icon,
                Group = name,
                GroupIcon = proto.Icon,
                ParentGroup = proto.Grouped ? Loc.GetString("duo-emote-group") : null,
                ParentGroupIcon = proto.Grouped ? GroupIcon : null,
                Priority = proto.Priority,
                Act = () => TryOffer(user, target, protoId, choiceId),
            });
        }
    }

    private bool CanParticipate(EntityUid uid, DuoEmotePrototype proto, bool checkHands = true)
    {
        return _mobState.IsAlive(uid)
            && _actionBlocker.CanInteract(uid, null)
            && (!checkHands || proto.FreeHands <= 0 || _hands.CountFreeHands(uid) >= proto.FreeHands);
    }

    private EntityUid? GetOfferableItem(EntityUid uid)
    {
        if (_hands.GetActiveItem(uid) is not { } item
            || HasComp<VirtualItemComponent>(item)
            || !_hands.CanDrop(uid, item))
            return null;

        return item;
    }

    private bool InRange(EntityUid a, EntityUid b, float range)
    {
        return _interaction.InRangeUnobstructed(a, b, range);
    }

    public bool TryOffer(EntityUid user, EntityUid target, ProtoId<DuoEmotePrototype> emote, string? choice)
    {
        if (_net.IsClient || user == target || !_proto.Resolve(emote, out var proto))
            return false;

        if (TryComp<DuoEmoteOfferingComponent>(target, out var incoming) && incoming.Target == user && incoming.Emote == emote)
            return TryAccept(user, target, choice);

        if (!CanParticipate(user, proto, !proto.GiveItem) || !_mobState.IsAlive(target))
            return false;

        EntityUid? item = null;
        if (proto.GiveItem && (item = GetOfferableItem(user)) == null)
            return false;

        if (!InRange(user, target, proto.Range))
        {
            _popup.PopupEntity(Loc.GetString("duo-emote-too-far", ("target", Identity.Entity(target, EntityManager))), user, user);
            return false;
        }

        if (proto.Choices.Count > 0 && proto.Choices.Find(c => c.Id == choice) == null)
            return false;

        if (HasComp<DuoEmoteOfferingComponent>(user))
            EndOffer(user);

        var offering = EnsureComp<DuoEmoteOfferingComponent>(user);
        offering.Target = target;
        offering.Emote = emote;
        offering.Choice = choice;
        offering.Item = item;
        offering.ExpiresAt = _timing.CurTime + proto.Timeout;
        Dirty(user, offering);

        var countdown = (_timing.CurTime, offering.ExpiresAt);
        _alerts.ShowAlert(user, offering.OfferingAlert, cooldown: countdown);
        _alerts.ShowAlert(target, proto.Alert, cooldown: countdown);

        SendEmote(user, target, proto.OfferMessage, ("item", item ?? EntityUid.Invalid));
        _popup.PopupEntity(Loc.GetString(proto.OfferPopup,
                ("target", Identity.Entity(user, EntityManager)),
                ("item", item ?? EntityUid.Invalid)),
            target,
            target,
            PopupType.Medium);
        return true;
    }

    public bool TryAccept(EntityUid accepter, EntityUid offerer, string? choice)
    {
        if (_net.IsClient
            || !TryComp<DuoEmoteOfferingComponent>(offerer, out var offering)
            || offering.Target != accepter
            || !_proto.Resolve(offering.Emote, out var proto))
            return false;

        if (!_mobState.IsAlive(offerer) || !CanParticipate(accepter, proto))
        {
            _popup.PopupEntity(Loc.GetString("duo-emote-cannot"), accepter, accepter);
            return false;
        }

        if (!InRange(accepter, offerer, proto.Range))
        {
            _popup.PopupEntity(Loc.GetString("duo-emote-too-far", ("target", Identity.Entity(offerer, EntityManager))), accepter, accepter);
            return false;
        }

        if (proto.Piggyback is { } piggyback)
        {
            var carrier = piggyback.OffererRides ? accepter : offerer;
            var rider = piggyback.OffererRides ? offerer : accepter;
            if (!_carrying.CanPiggyback(carrier, rider))
            {
                _popup.PopupEntity(Loc.GetString("duo-emote-piggyback-fail"), accepter, accepter);
                return false;
            }
        }

        var offeredItem = offering.Item;
        if (proto.GiveItem && (offeredItem is not { } given || !_hands.IsHolding(offerer, given)))
        {
            EndOffer(offerer);
            return false;
        }

        var offererChoice = offering.Choice;
        EndOffer(offerer);
        Complete(proto, offerer, accepter, offererChoice, choice, offeredItem);
        return true;
    }

    private void Complete(DuoEmotePrototype proto,
        EntityUid offerer,
        EntityUid accepter,
        string? offererChoice,
        string? accepterChoice,
        EntityUid? item)
    {
        if (proto.GiveItem && item is { } given && !TryGiveItem(offerer, accepter, given))
            return;

        if (proto.Choices.Count > 0)
        {
            var mine = proto.Choices.Find(c => c.Id == offererChoice) ?? _random.Pick(proto.Choices);
            var theirs = proto.Choices.Find(c => c.Id == accepterChoice) ?? _random.Pick(proto.Choices);

            SendEmote(offerer, accepter, mine.Message);
            SendEmote(accepter, offerer, theirs.Message);
        }
        else
        {
            var message = proto.AcceptMessage;
            if (proto.AllHandsMessage != null
                && _hands.CountFreeHands(offerer) >= proto.AllHandsFreeHands
                && _hands.CountFreeHands(accepter) >= proto.AllHandsFreeHands)
                message = proto.AllHandsMessage;

            if (message is { } accept)
                SendEmote(accepter, offerer, accept, ("item", item ?? EntityUid.Invalid));
        }

        if (proto.Sound != null)
            _audio.PlayPvs(proto.Sound, accepter);

        if (proto.Piggyback is { } piggyback)
        {
            var carrier = piggyback.OffererRides ? accepter : offerer;
            var rider = piggyback.OffererRides ? offerer : accepter;
            _carrying.TryPiggyback(carrier, rider);
        }

        _interaction.DoContactInteraction(offerer, accepter);
    }

    private bool TryGiveItem(EntityUid offerer, EntityUid accepter, EntityUid item)
    {
        if (!_hands.TryDrop(offerer, item, checkActionBlocker: false))
            return false;

        if (_hands.TryPickupAnyHand(accepter, item, checkActionBlocker: false))
            return true;

        _hands.TryPickupAnyHand(offerer, item, checkActionBlocker: false);
        _popup.PopupEntity(Loc.GetString("duo-emote-cannot"), accepter, accepter);
        return false;
    }

    public void Retract(EntityUid offerer)
    {
        if (_net.IsClient
            || !TryComp<DuoEmoteOfferingComponent>(offerer, out var offering)
            || !_proto.Resolve(offering.Emote, out var proto))
            return;

        var target = offering.Target;
        var item = offering.Item;
        EndOffer(offerer);

        if (proto.RetractMessage is { } retract && Exists(target))
            SendEmote(offerer, target, retract, ("item", item ?? EntityUid.Invalid));
    }

    private void Expire(EntityUid offerer, DuoEmoteOfferingComponent offering)
    {
        var target = offering.Target;
        var item = offering.Item;
        var message = _proto.Resolve(offering.Emote, out var proto) ? proto.ExpireMessage : null;
        EndOffer(offerer);

        if (message is { } expire && Exists(target))
            SendEmote(offerer, target, expire, ("item", item ?? EntityUid.Invalid));
    }

    private void EndOffer(EntityUid offerer)
    {
        if (!TryComp<DuoEmoteOfferingComponent>(offerer, out var offering))
            return;

        var target = offering.Target;
        var emote = offering.Emote;
        _alerts.ClearAlert(offerer, offering.OfferingAlert);
        RemComp<DuoEmoteOfferingComponent>(offerer);

        if (!Exists(target) || !_proto.Resolve(emote, out var proto))
            return;

        var query = EntityQueryEnumerator<DuoEmoteOfferingComponent>();
        while (query.MoveNext(out _, out var other))
        {
            if (other.Target == target
                && _proto.Resolve(other.Emote, out var otherProto)
                && otherProto.Alert == proto.Alert)
                return;
        }

        _alerts.ClearAlert(target, proto.Alert);
    }

    private void SendEmote(EntityUid source, EntityUid target, LocId message, params (string, object)[] extraArgs)
    {
        var args = new List<(string, object)>
        {
            ("user", Identity.Entity(source, EntityManager)),
            ("target", Identity.Entity(target, EntityManager)),
        };
        args.AddRange(extraArgs);

        _chat.TrySendInGameICMessage(source,
            Loc.GetString(message, args.ToArray()),
            InGameICChatType.Emote,
            ChatTransmitRange.Normal,
            ignoreActionBlocker: true);
    }

    [SubscribeLocalEvent]
    private void OnAcceptAlert(Entity<AlertsComponent> ent, ref AcceptDuoEmoteAlertEvent args)
    {
        if (args.Handled || _net.IsClient)
            return;

        EntityUid? best = null;
        var bestDistance = float.MaxValue;
        var ourPos = Transform(ent).Coordinates;
        var query = EntityQueryEnumerator<DuoEmoteOfferingComponent, TransformComponent>();
        while (query.MoveNext(out var offerer, out var offering, out var xform))
        {
            if (offering.Target != ent.Owner
                || !_proto.Resolve(offering.Emote, out var proto)
                || proto.Alert != args.AlertId
                || !xform.Coordinates.TryDistance(EntityManager, ourPos, out var distance)
                || distance >= bestDistance)
                continue;

            best = offerer;
            bestDistance = distance;
        }

        if (best is not { } found)
        {
            _alerts.ClearAlert(ent.Owner, args.AlertId);
            return;
        }

        args.Handled = true;
        TryAccept(ent, found, null);
    }

    [SubscribeLocalEvent]
    private void OnRetractAlert(Entity<DuoEmoteOfferingComponent> ent, ref RetractDuoEmoteAlertEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        Retract(ent);
    }

    [SubscribeLocalEvent]
    private void OnOffererShutdown(Entity<DuoEmoteOfferingComponent> ent, ref ComponentShutdown args)
    {
        if (_net.IsClient || TerminatingOrDeleted(ent))
            return;

        _alerts.ClearAlert(ent.Owner, ent.Comp.OfferingAlert);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        _toUpdate.Clear();
        var query = EntityQueryEnumerator<DuoEmoteOfferingComponent>();
        while (query.MoveNext(out var uid, out var offering))
        {
            _toUpdate.Add((uid, offering));
        }

        foreach (var (uid, offering) in _toUpdate)
        {
            if (TerminatingOrDeleted(offering.Target)
                || !_proto.Resolve(offering.Emote, out var proto)
                || !_mobState.IsAlive(uid)
                || !_mobState.IsAlive(offering.Target)
                || proto.GiveItem && !_hands.IsHolding(uid, offering.Item))
            {
                EndOffer(uid);
                continue;
            }

            if (now >= offering.ExpiresAt)
            {
                Expire(uid, offering);
                continue;
            }

            if (!InRange(uid, offering.Target, proto.Range + BreakRangeBonus))
            {
                _popup.PopupEntity(Loc.GetString("duo-emote-out-of-range"), uid, uid);
                EndOffer(uid);
            }
        }
    }
}
