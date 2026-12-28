// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Administration.UI;
using Content.Server.EUI;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server.Administration.Commands;

[AdminCommand(AdminFlags.Server)]
public sealed class SunlightUiCommand : LocalizedCommands
{
    [Dependency] private readonly EuiManager _euis = default!;

    public override string Command => "sunlightui";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        // Bind the demo controls to a player session so the server console never opens an orphaned window.
        if (shell.Player is not { } player)
        {
            shell.WriteError(Loc.GetString("shell-cannot-run-command-from-server"));
            return;
        }

        _euis.OpenEui(new StationSunlightEui(), player);
    }
}
