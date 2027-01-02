using System.Linq;
using Content.Server.Administration;
using Content.Server.Database;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Console;

namespace Content.Goobstation.Server.MentorHelp.Commands;

[AdminCommand(AdminFlags.Ban)]
public sealed partial class MentorAddCommand : LocalizedEntityCommands
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private MentorHelpSystem _mentorHelp = default!;

    public override string Command => "mentoradd";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            shell.WriteLine(Help);
            return;
        }

        if (await _locator.LookupIdByNameAsync(args[0].Trim()) is not { } data)
        {
            shell.WriteError(Loc.GetString("cmd-mentor-player-not-found", ("player", args[0])));
            return;
        }

        var roles = await _db.GetJobWhitelists(data.UserId);
        if (roles.Contains(MentorHelpSystem.MentorRole))
        {
            shell.WriteLine(Loc.GetString("cmd-mentoradd-already", ("player", data.Username)));
            return;
        }

        _mentorHelp.SetMentor(data.UserId, data.Username, true, shell.Player);
        shell.WriteLine(Loc.GetString("cmd-mentoradd-added", ("player", data.Username)));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(_player.Sessions.Select(session => session.Name), Loc.GetString("cmd-mentor-hint-player"))
            : CompletionResult.Empty;
    }
}
