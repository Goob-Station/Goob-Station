using Content.Goobstation.Shared.Power.PTL;
using Content.Shared.Database;

namespace Content.Goobstation.Server.Power.PTL;

public sealed partial class PTLSystem
{
    private void InitializeUi()
    {
        Subs.BuiEvents<PTLComponent>(PTLUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
            subs.Event<PTLToggleInputMessage>(OnToggleInput);
            subs.Event<PTLToggleOutputMessage>(OnToggleOutput);
            subs.Event<PTLSetInputMessage>(OnSetInput);
            subs.Event<PTLSetOutputMessage>(OnSetOutput);
        });
    }

    private void OnUiOpened(Entity<PTLComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent, true);
    }

    private void OnToggleInput(Entity<PTLComponent> ent, ref PTLToggleInputMessage args)
    {
        ent.Comp.InputEnabled = !ent.Comp.InputEnabled;
        _audio.PlayPvs(ent.Comp.InputToggleSound, ent.Owner);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):user} set the input of {ToPrettyString(ent):entity} to {ent.Comp.InputEnabled}");
        Dirty(ent);
        UpdateUi(ent, true);
    }

    private void OnToggleOutput(Entity<PTLComponent> ent, ref PTLToggleOutputMessage args)
    {
        ent.Comp.OutputEnabled = !ent.Comp.OutputEnabled;
        _audio.PlayPvs(ent.Comp.OutputEnabled ? ent.Comp.OutputToggleSound : ent.Comp.InputToggleSound, ent.Owner);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.Actor):user} set the output of {ToPrettyString(ent):entity} to {ent.Comp.OutputEnabled}");
        Dirty(ent);
        UpdateUi(ent, true);
    }

    private void OnSetInput(Entity<PTLComponent> ent, ref PTLSetInputMessage args)
    {
        if (!Enum.IsDefined(args.Unit))
            return;

        ent.Comp.InputNumber = Math.Clamp(args.Number, 0, ent.Comp.MaxSetpointNumber);
        ent.Comp.InputUnit = args.Unit;
        UpdateUi(ent, true);
    }

    private void OnSetOutput(Entity<PTLComponent> ent, ref PTLSetOutputMessage args)
    {
        if (args.Unit is not (PTLPowerUnit.Megawatt or PTLPowerUnit.Gigawatt))
            return;

        ent.Comp.OutputNumber = Math.Clamp(args.Number, 1, ent.Comp.MaxSetpointNumber);
        ent.Comp.OutputUnit = args.Unit;
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):user} set the output of {ToPrettyString(ent):entity} to {ent.Comp.OutputNumber} {ent.Comp.OutputUnit}");
        UpdateUi(ent, true);
    }

    private void UpdateUi(Entity<PTLComponent> ent, bool force = false)
    {
        if (!force && !_ui.IsUiOpen(ent.Owner, PTLUiKey.Key))
            return;

        var ptl = ent.Comp;

        var state = new PTLBoundUserInterfaceState(
            ptl.Charge,
            ptl.Capacity,
            ptl.GridSurplus,
            ptl.InputEnabled,
            ptl.Inputting,
            ptl.InputPulling,
            ptl.InputNumber,
            ptl.InputUnit,
            ptl.OutputEnabled,
            ptl.Firing,
            ptl.Obstructed,
            ptl.OutputLevel,
            ptl.OutputNumber,
            ptl.OutputUnit,
            ptl.MinimumOutput,
            ptl.TotalEarnings,
            ptl.TotalEnergy);

        _ui.SetUiState(ent.Owner, PTLUiKey.Key, state);
    }
}
