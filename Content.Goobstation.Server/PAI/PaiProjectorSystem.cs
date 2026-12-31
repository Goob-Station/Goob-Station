using System.Linq;
using Content.Goobstation.Shared.PAI;
using Content.Server._EinsteinEngines.Language;
using Content.Server.Actions;
using Content.Server.Mind;
using Content.Shared._EinsteinEngines.Language.Components;
using Content.Shared.Actions.Components;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Content.Shared.Speech.Components;
using Content.Shared.Storage.Components;
using Robust.Server.Audio;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.PAI;

public sealed partial class PaiProjectorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private PaiHologramInteractionSystem _hologram = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(0.25);

    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var query = EntityQueryEnumerator<PaiHologramComponent>();
        while (query.MoveNext(out var uid, out var hologram))
        {
            if (hologram.Card is not { } card)
                continue;

            if (!TryComp<PaiProjectorComponent>(card, out var projector))
            {
                QueueDel(uid);
                continue;
            }

            if (projector.Hologram != uid)
                continue;

            MoveActionsToHologram((card, projector), uid);
            UpdateSource(card, (uid, hologram));
            UpdateLeash((card, projector), (uid, hologram));
        }
    }

    public bool TryProject(Entity<PaiProjectorComponent> ent)
    {
        if (ent.Comp.Hologram != null
            || !_mind.TryGetMind(ent, out var mindId, out var mind)
            || mind.OwnedEntity != ent.Owner
            || mind.IsVisitingEntity)
            return false;

        if (GetProjectionBlocker(ent) is { } reason)
        {
            _popup.PopupEntity(Loc.GetString(reason), ent, ent);
            return false;
        }

        var source = GetSource(ent);
        var hologram = Spawn(ent.Comp.HologramPrototype, _transform.GetMoverCoordinates(source));
        var comp = EnsureComp<PaiHologramComponent>(hologram);
        comp.Card = ent;
        comp.Source = source;
        comp.Color = ent.Comp.ProjectionColor;
        comp.LeashRange = ent.Comp.LeashRange;
        comp.ProjectedAt = _timing.CurTime;
        _hologram.SetChassis((hologram, comp), ent.Comp.Chassis);

        ent.Comp.Hologram = hologram;
        UpdateLight(ent);
        _metaData.SetEntityName(hologram, Name(ent));
        CopySpeech(ent, hologram);
        MoveActionsToHologram(ent, hologram);
        _mind.Visit(mindId, hologram, mind);

        SetToggleCooldown(ent, ent.Comp.ToggleCooldown);
        _audio.PlayPvs(ent.Comp.ProjectSound, hologram);
        _popup.PopupEntity(Loc.GetString("pai-holoform-appear", ("name", Name(hologram))), hologram);
        return true;
    }

    public void Recall(Entity<PaiProjectorComponent> ent, bool disrupted = false)
    {
        if (ent.Comp.Hologram is not { } hologram)
            return;

        ent.Comp.Hologram = null;

        if (!TerminatingOrDeleted(hologram))
        {
            _popup.PopupCoordinates(Loc.GetString("pai-holoform-disappear", ("name", Name(hologram))),
                Transform(hologram).Coordinates);
        }

        UpdateLight(ent);
        ReturnActions(ent, hologram);
        ReturnLanguage(ent, hologram);

        if (!TerminatingOrDeleted(ent)
            && TryComp<MindContainerComponent>(ent, out var container)
            && container.Mind is { } mindId
            && TryComp<MindComponent>(mindId, out var mind)
            && mind.VisitingEntity == hologram)
            _mind.UnVisit(mindId, mind);

        SetToggleCooldown(ent, disrupted ? ent.Comp.DisruptCooldown : ent.Comp.ToggleCooldown);

        if (!TerminatingOrDeleted(hologram))
            QueueDel(hologram);
    }

    private string? GetProjectionBlocker(Entity<PaiProjectorComponent> ent)
    {
        UpdateHealth(ent);

        if (!ent.Comp.HoloformAllowed)
            return "pai-holoform-blocked";

        if (ent.Comp.Broken)
            return "pai-holoform-repairing";

        if (_timing.CurTime < ent.Comp.NextToggle)
            return "pai-holoform-recharging";

        if (Transform(ent).MapID == MapId.Nullspace || IsEnclosed(ent))
            return "pai-holoform-enclosed";

        return null;
    }

    private bool IsEnclosed(EntityUid uid)
    {
        while (uid.IsValid())
        {
            if (HasComp<InsideEntityStorageComponent>(uid))
                return true;

            uid = Transform(uid).ParentUid;
        }

        return false;
    }

    private EntityUid GetSource(EntityUid card)
    {
        return _container.TryGetOuterContainer(card, Transform(card), out var container)
            ? container.Owner
            : card;
    }

    private void UpdateSource(EntityUid card, Entity<PaiHologramComponent> hologram)
    {
        var source = GetSource(card);
        if (hologram.Comp.Source == source)
            return;

        hologram.Comp.Source = source;
        Dirty(hologram);
    }

    private void UpdateLeash(Entity<PaiProjectorComponent> card, Entity<PaiHologramComponent> hologram)
    {
        var cardPosition = _transform.GetMapCoordinates(card.Owner);
        if (cardPosition.MapId == MapId.Nullspace)
        {
            Recall(card);
            return;
        }

        var hologramPosition = _transform.GetMapCoordinates(hologram.Owner);
        if (cardPosition.InRange(hologramPosition, card.Comp.LeashRange))
            return;

        _container.TryRemoveFromContainer(hologram.Owner, true);
        _transform.SetCoordinates(hologram, _transform.GetMoverCoordinates(card.Owner));
        _transform.AttachToGridOrMap(hologram);
        hologram.Comp.ProjectedAt = _timing.CurTime;
        Dirty(hologram);
        _popup.PopupEntity(Loc.GetString("pai-holoform-leash"), hologram, hologram);
    }

    private void SetToggleCooldown(Entity<PaiProjectorComponent> ent, TimeSpan cooldown)
    {
        var end = _timing.CurTime + cooldown;
        if (end <= ent.Comp.NextToggle)
            return;

        ent.Comp.NextToggle = end;
        if (ent.Comp.ToggleActionEntity is { } action && !TerminatingOrDeleted(action))
            _actions.SetCooldown(action, cooldown);
    }

    private void UpdateHealth(Entity<PaiProjectorComponent> ent)
    {
        var elapsed = (float) (_timing.CurTime - ent.Comp.HealthUpdated).TotalSeconds;
        ent.Comp.HealthUpdated = _timing.CurTime;
        ent.Comp.Health = Math.Clamp(ent.Comp.Health + elapsed * ent.Comp.HealthRegen, 0f, ent.Comp.MaxHealth);

        if (ent.Comp.Health >= ent.Comp.MaxHealth)
            ent.Comp.Broken = false;
    }

    private void CopySpeech(EntityUid card, EntityUid hologram)
    {
        if (TryComp<LanguageKnowledgeComponent>(card, out var knowledge))
            EntityManager.CopyComponent(card, hologram, knowledge);

        if (TryComp<IntrinsicRadioTransmitterComponent>(card, out var transmitter))
            EntityManager.CopyComponent(card, hologram, transmitter);

        _language.UpdateEntityLanguages(hologram);

        if (TryComp<LanguageSpeakerComponent>(card, out var speaker))
            _language.SetLanguage(hologram, speaker.CurrentLanguage);
    }

    private void ReturnLanguage(EntityUid card, EntityUid hologram)
    {
        if (TerminatingOrDeleted(card)
            || !HasComp<LanguageSpeakerComponent>(card)
            || !TryComp<LanguageSpeakerComponent>(hologram, out var speaker))
            return;

        _language.SetLanguage(card, speaker.CurrentLanguage);
    }

    private void MoveActionsToHologram(Entity<PaiProjectorComponent> card, EntityUid hologram)
    {
        if (!TryComp<ActionsComponent>(card, out var actions) || actions.Actions.Count == 0)
            return;

        var scream = CompOrNull<VocalComponent>(card)?.ScreamActionEntity;
        foreach (var action in actions.Actions.ToArray())
        {
            if (action != scream)
                _actions.AddActionDirect(hologram, action);
        }
    }

    private void ReturnActions(EntityUid card, EntityUid hologram)
    {
        if (!TryComp<ActionsComponent>(hologram, out var actions))
            return;

        var hasMind = TryComp<MindContainerComponent>(card, out var container) && container.HasMind;
        foreach (var action in actions.Actions.ToArray())
        {
            if (_actions.GetAction(action) is not { } ent || ent.Comp.Container == hologram)
                continue;

            if (!hasMind && HasComp<MindComponent>(ent.Comp.Container))
                _actions.RemoveAction(hologram, action);
            else
                _actions.AddActionDirect(card, action);
        }
    }
}
