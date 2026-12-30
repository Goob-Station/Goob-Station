// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Content.Shared.Eui;
using Content.Shared.Light;
using Robust.Shared.Configuration;

namespace Content.Server.Administration.UI;

public sealed class StationSunlightEui : BaseEui
{
    private readonly IAdminManager _admins = IoCManager.Resolve<IAdminManager>();
    private readonly IConfigurationManager _cfg = IoCManager.Resolve<IConfigurationManager>();
    private readonly List<Action> _unsubscribe = new();

    public override void Opened()
    {
        foreach (var option in StationSunlightSettings.Options)
        {
            switch (option.CVar)
            {
                case CVarDef<bool> toggle:
                    Watch(toggle);
                    break;
                case CVarDef<int> integer:
                    Watch(integer);
                    break;
                case CVarDef<float> scalar:
                    Watch(scalar);
                    break;
            }
        }

        Watch(CCVars.StationSunlightColor);
        Watch(CCVars.StationSunlightSkyColor);
        StateDirty();
    }

    // Mirror console edits and other open panels so every administrator sees the authoritative values.
    private void Watch<T>(CVarDef<T> cvar) where T : notnull
    {
        void Changed(T _) => StateDirty();
        _cfg.OnValueChanged(cvar, Changed);
        _unsubscribe.Add(() => _cfg.UnsubValueChanged(cvar, Changed));
    }

    public override void Closed()
    {
        foreach (var unsubscribe in _unsubscribe)
            unsubscribe();
        _unsubscribe.Clear();
    }

    public override EuiStateBase GetNewState()
    {
        var options = StationSunlightSettings.Options;
        var values = new SunlightSettingValue[options.Count];
        for (var i = 0; i < values.Length; i++)
        {
            var option = options[i];
            var value = option.CVar switch
            {
                CVarDef<bool> toggle => _cfg.GetCVar(toggle) ? 1f : 0f,
                CVarDef<int> integer => _cfg.GetCVar(integer),
                CVarDef<float> scalar => _cfg.GetCVar(scalar),
                _ => 0f,
            };
            values[i] = new SunlightSettingValue(option.Setting, value);
        }

        var color = Color.FromHex(_cfg.GetCVar(CCVars.StationSunlightColor),
            Color.FromHex(CCVars.StationSunlightColor.DefaultValue)).WithAlpha(1f);
        var skyColor = StationSunlightSettings.ResolveSky(_cfg.GetCVar(CCVars.StationSunlightSkyColor), 1f);
        return new StationSunlightSettingsState(values, color, skyColor);
    }

    public override void HandleMessage(EuiMessageBase message)
    {
        base.HandleMessage(message);
        if (message is not StationSunlightSettingsChange change || IsShutDown)
            return;

        // Recheck permissions at edit time so an open window cannot outlive the admin grant.
        if (!_admins.HasAdminFlag(Player, AdminFlags.Server))
        {
            Close();
            return;
        }

        var options = StationSunlightSettings.Options;
        // Reject oversized requests and skip invalid values before writing shared configuration.
        if (change.Values == null || change.Values.Length > options.Count)
            return;

        foreach (var entry in change.Values)
        {
            var index = (int) entry.Setting;
            if (index >= options.Count || !float.IsFinite(entry.Value))
                continue;

            var option = options[index];
            var value = Math.Clamp(entry.Value, option.Min, option.Max);
            switch (option.CVar)
            {
                case CVarDef<bool> toggle:
                    _cfg.SetCVar(toggle, value >= 0.5f);
                    break;
                case CVarDef<int> integer:
                    _cfg.SetCVar(integer, (int) MathF.Round(value));
                    break;
                case CVarDef<float> scalar:
                    _cfg.SetCVar(scalar, MathF.Round(value, option.Decimals));
                    break;
            }
        }

        ApplyColor(CCVars.StationSunlightColor, change.Color);
        ApplyColor(CCVars.StationSunlightSkyColor, change.SkyColor);
        StateDirty();
    }

    // Keep malformed colors out of replicated CVars regardless of the client input path.
    private void ApplyColor(CVarDef<string> cvar, Color? requested)
    {
        if (requested is not { } color || !float.IsFinite(color.R) || !float.IsFinite(color.G) || !float.IsFinite(color.B))
            return;

        var value = new Color(Math.Clamp(color.R, 0f, 1f), Math.Clamp(color.G, 0f, 1f), Math.Clamp(color.B, 0f, 1f));
        _cfg.SetCVar(cvar, value.ToHex());
    }
}
