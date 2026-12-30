// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Client.Eui;
using Content.Shared.Eui;
using Content.Shared.Light;

namespace Content.Client.Administration.UI;

public sealed class StationSunlightEui : BaseEui
{
    private readonly StationSunlightWindow _window;

    public StationSunlightEui()
    {
        _window = new StationSunlightWindow(SendMessage);
        _window.OnClose += CloseRequested;
    }

    public override void Opened() => _window.OpenCentered();

    public override void Closed()
    {
        _window.OnClose -= CloseRequested;
        _window.Close();
    }

    public override void HandleState(EuiStateBase state)
    {
        if (state is StationSunlightSettingsState settings)
            _window.Apply(settings);
    }

    // Flush buffered slider edits while the server EUI can still accept them.
    private void CloseRequested()
    {
        _window.FlushChanges();
        SendMessage(new CloseEuiMessage());
    }
}
