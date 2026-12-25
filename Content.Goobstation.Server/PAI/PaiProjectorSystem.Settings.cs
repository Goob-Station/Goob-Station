using Content.Goobstation.Shared.PAI;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Shared.Database;
using Content.Shared.Mind.Components;
using Content.Shared.Verbs;
using Robust.Server.Player;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.PAI;

public sealed partial class PaiProjectorSystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<PaiProjectorComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanComplexInteract || args.User == ent.Owner)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("pai-settings-verb"),
            Act = () =>
            {
                UpdateSettings(ent);
                _ui.TryOpenUi(ent.Owner, PaiUiKey.Settings, user);
            },
        });
    }

    [SubscribeLocalEvent]
    private void OnMindAdded(Entity<PaiProjectorComponent> ent, ref MindAddedMessage args)
    {
        EnsureHostScanner(ent);

        if (!string.IsNullOrWhiteSpace(ent.Comp.Directives))
            SendDirectives(ent);
    }

    [SubscribeLocalEvent]
    private void OnReadDirectives(Entity<PaiProjectorComponent> ent, ref PaiReadDirectivesActionEvent args)
    {
        SendDirectives(ent);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnChooseChassis(Entity<PaiProjectorComponent> ent, ref PaiChooseChassisActionEvent args)
    {
        args.Handled = _ui.TryToggleUi(ent.Owner, PaiUiKey.Chassis, args.Performer);
    }

    [SubscribeLocalEvent]
    private void OnSelectChassis(Entity<PaiProjectorComponent> ent, ref PaiSelectChassisMessage args)
    {
        if (args.Actor != ent.Owner && args.Actor != ent.Comp.Hologram || !_prototype.HasIndex(args.Chassis))
            return;

        ent.Comp.Chassis = args.Chassis;
        _ui.CloseUi(ent.Owner, PaiUiKey.Chassis, args.Actor);

        if (!TryComp<PaiHologramComponent>(ent.Comp.Hologram, out var hologram))
            return;

        _hologram.SetChassis((ent.Comp.Hologram.Value, hologram), args.Chassis);
    }

    [SubscribeLocalEvent]
    private void OnSetLeashRange(Entity<PaiProjectorComponent> ent, ref PaiSetLeashRangeMessage args)
    {
        if (!PaiUiKey.Settings.Equals(args.UiKey))
            return;

        ent.Comp.LeashRange = Math.Clamp(args.Range, ent.Comp.MinLeashRange, ent.Comp.MaxLeashRange);
        UpdateSettings(ent);

        if (!TryComp<PaiHologramComponent>(ent.Comp.Hologram, out var hologram))
            return;

        hologram.LeashRange = ent.Comp.LeashRange;
        Dirty(ent.Comp.Hologram.Value, hologram);
    }

    [SubscribeLocalEvent]
    private void OnSetHoloformAllowed(Entity<PaiProjectorComponent> ent, ref PaiSetHoloformAllowedMessage args)
    {
        if (!PaiUiKey.Settings.Equals(args.UiKey))
            return;

        ent.Comp.HoloformAllowed = args.Allowed;
        if (!args.Allowed)
            Recall(ent);

        UpdateSettings(ent);
    }

    [SubscribeLocalEvent]
    private void OnSetDirectives(Entity<PaiProjectorComponent> ent, ref PaiSetDirectivesMessage args)
    {
        if (!PaiUiKey.Settings.Equals(args.UiKey))
            return;

        var directives = args.Directives.Trim();
        if (directives.Length > ent.Comp.MaxDirectivesLength)
            directives = directives[..ent.Comp.MaxDirectivesLength];

        if (directives == ent.Comp.Directives)
            return;

        ent.Comp.Directives = directives;
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):player} set the directives of {ToPrettyString(ent.Owner):entity} to: {directives}");

        SendDirectives(ent);
        UpdateSettings(ent);
    }

    private void SendDirectives(Entity<PaiProjectorComponent> ent)
    {
        if (!_mind.TryGetMind(ent, out _, out var mind) || !_player.TryGetSessionById(mind.UserId, out var session))
            return;

        var message = string.IsNullOrWhiteSpace(ent.Comp.Directives)
            ? Loc.GetString("pai-directives-none")
            : Loc.GetString("pai-directives-message", ("directives", ent.Comp.Directives));

        _chat.DispatchServerMessage(session, message, true);
    }

    private void UpdateSettings(Entity<PaiProjectorComponent> ent)
    {
        _ui.SetUiState(ent.Owner, PaiUiKey.Settings, new PaiSettingsState(
            ent.Comp.LeashRange,
            ent.Comp.MinLeashRange,
            ent.Comp.MaxLeashRange,
            ent.Comp.HoloformAllowed,
            ent.Comp.Directives,
            ent.Comp.MaxDirectivesLength));
    }
}
