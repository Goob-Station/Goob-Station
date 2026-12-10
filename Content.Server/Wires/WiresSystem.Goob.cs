using System.Linq;
using Content.Goobstation.Common.Silicons.Components;
using Content.Server.Power.Components;
using Content.Server.Silicons.StationAi;
using Content.Shared.Database;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Tools.Components;
using Content.Shared.Wires;

namespace Content.Server.Wires;

/// <summary>
/// Whether the station AI disabled a wire, and whether crew also cut it by hand.
/// </summary>
public enum DigitalWireState : byte
{
    None,
    AiDisabled,
    AiDisabledHandCut,
}

public sealed partial class Wire
{
    [ViewVariables]
    public DigitalWireState DigitalState { get; set; }

    /// <summary>
    /// Whether the station AI disabled this wire.
    /// </summary>
    public bool IsDigital => DigitalState != DigitalWireState.None;

    /// <summary>
    /// Whether crew cut a wire that the AI had disabled.
    /// </summary>
    public bool IsHandCut => DigitalState == DigitalWireState.AiDisabledHandCut;

    /// <summary>
    /// What the wire looks like: AI disables are invisible.
    /// </summary>
    public bool ShownCut => IsDigital ? IsHandCut : IsCut;
}

public sealed partial class WiresSystem
{
    [Dependency] private readonly SharedPowerReceiverSystem _aiPower = default!;

    /// <summary>
    /// Lets the station AI interact with an entity if it needs APC power.
    /// </summary>
    public void EnsureAiWhitelist(EntityUid uid)
    {
        if (HasComp<ApcPowerReceiverComponent>(uid))
            EnsureComp<StationAiWhitelistComponent>(uid);
    }

    private bool TryAiWireAction(EntityUid uid, WiresComponent wires, WiresActionMessage args)
    {
        var user = args.Actor;
        if (!HasComp<StationAiHeldComponent>(user))
            return false;

        if (!TryComp<StationAiWhitelistComponent>(uid, out var whitelist)
            || !whitelist.Enabled
            || TryGetWire(uid, args.Id, wires) is not { } wire
            || wire.Action is AiInteractWireAction
            || wires.WiresQueue.Contains(wire.Id))
        {
            RefuseAiWireAction(uid, user);
            return true;
        }

        var disable = args.Action == WiresAction.Cut && !wire.IsCut;
        var enable = args.Action != WiresAction.Pulse && wire.IsDigital;

        if (disable && _aiPower.IsPowered(uid) && (wire.Action == null || wire.Action.Cut(user, wire)))
        {
            wire.IsCut = true;
            wire.DigitalState = DigitalWireState.AiDisabled;
        }
        else if (enable && (wire.IsHandCut || wire.Action == null || wire.Action.Mend(user, wire)))
        {
            wire.IsCut = wire.IsHandCut;
            wire.DigitalState = DigitalWireState.None;
        }
        else
        {
            RefuseAiWireAction(uid, user);
            return true;
        }

        // No shitters
        AdminLogger.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(user):user} digitally {(wire.IsDigital ? "disabled" : "enabled")} a {wire.Color} wire on {ToPrettyString(uid):target}");

        wire.Action?.Update(wire);
        UpdateDigitalMarker(uid, wires);
        UpdateUserInterface(uid);
        return true;
    }

    private void RefuseAiWireAction(EntityUid uid, EntityUid user)
    {
        _popupSystem.PopupEntity(Loc.GetString("station-ai-digital-wire-refused"), uid, user, PopupType.MediumCaution);
    }

    /// <summary>
    /// Crew using a tool on an AI disabled wire only changes how it looks.
    /// The disable stays until the AI wire is cut.
    /// </summary>
    private void HandleDigitalWire(EntityUid uid, EntityUid toolEntity, ToolComponent? tool, Wire wire, WiresAction action, WiresComponent wires)
    {
        if (!Resolve(toolEntity, ref tool)
            || !Tool.HasQuality(toolEntity, action == WiresAction.Pulse ? PulsingQuality : CuttingQuality, tool))
            return;

        switch (action)
        {
            case WiresAction.Cut when !wire.IsHandCut:
                Tool.PlayToolSound(toolEntity, tool, null);
                wire.DigitalState = DigitalWireState.AiDisabledHandCut;
                break;
            case WiresAction.Mend when wire.IsHandCut:
                Tool.PlayToolSound(toolEntity, tool, null);
                wire.DigitalState = DigitalWireState.AiDisabled;
                break;
            case WiresAction.Pulse when !wire.IsHandCut:
                Audio.PlayPvs(wires.PulseSound, uid);
                break;
        }
    }

    /// <summary>
    /// Runs after someone physically cuts, mends or pulses a wire.
    /// </summary>
    private void AfterPhysicalWireAction(EntityUid uid, Wire changed, WiresComponent wires)
    {
        // Cutting the AI wire resets everything. Devices without one reset on any cut.
        if (changed.ShownCut
            && (changed.Action is AiInteractWireAction || !wires.WiresList.Any(w => w.Action is AiInteractWireAction)))
            ResetDigitalWires(uid, wires);

        UpdateDigitalMarker(uid, wires);
        UpdateUserInterface(uid);
    }

    private void ResetDigitalWires(EntityUid uid, WiresComponent wires)
    {
        foreach (var wire in wires.WiresList)
        {
            if (!wire.IsDigital)
                continue;

            if (!wire.IsHandCut)
            {
                if (wire.Action != null && !wire.Action.Mend(uid, wire))
                    continue;

                wire.IsCut = false;
            }

            wire.DigitalState = DigitalWireState.None;
            wire.Action?.Update(wire);
        }
    }

    private void UpdateDigitalMarker(EntityUid uid, WiresComponent wires)
    {
        foreach (var wire in wires.WiresList)
        {
            if (!wire.IsDigital)
                continue;

            EnsureComp<AiDigitalWiresComponent>(uid);
            return;
        }

        RemComp<AiDigitalWiresComponent>(uid);
    }
}
