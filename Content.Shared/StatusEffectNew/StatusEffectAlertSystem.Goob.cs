using Content.Goobstation.Common.StatusEffects;
using Content.Shared.StatusEffectNew.Components;

namespace Content.Shared.StatusEffectNew;

public sealed partial class StatusEffectAlertSystem
{
    private short? GetAlertSeverity(Entity<StatusEffectAlertComponent> ent)
    {
        if (!_alerts.TryGet(ent.Comp.Alert, out var alert) || !alert.SupportsSeverity)
            return null;

        var ev = new GetStatusEffectAlertSeverityEvent(alert.MinSeverity);
        RaiseLocalEvent(ent, ref ev);
        return Math.Clamp(ev.Severity, alert.MinSeverity, alert.MaxSeverity);
    }
}
