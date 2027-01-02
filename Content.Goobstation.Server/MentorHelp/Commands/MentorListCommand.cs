using Content.Server.Administration;
using Content.Server.Database;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Console;

namespace Content.Goobstation.Server.MentorHelp.Commands;

[AdminCommand(AdminFlags.Ban)]
public sealed partial class MentorListCommand : LocalizedEntityCommands
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IServerDbManager _db = default!;

    public override string Command => "mentorlist";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var names = await _db.GetRoleWhitelistedNamesAsync(MentorHelpSystem.MentorRole);
        if (names.Count == 0)
        {
            shell.WriteLine(Loc.GetString("cmd-mentorlist-none"));
            return;
        }

        foreach (var name in names)
        {
            var online = _player.TryGetSessionByUsername(name, out _);
            shell.WriteLine(Loc.GetString(online ? "cmd-mentorlist-online" : "cmd-mentorlist-offline", ("player", name)));
        }
    }
}
