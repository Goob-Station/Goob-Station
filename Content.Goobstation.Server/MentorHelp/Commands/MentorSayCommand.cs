using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Goobstation.Server.MentorHelp.Commands;

[AnyCommand]
public sealed partial class MentorSayCommand : LocalizedEntityCommands
{
    [Dependency] private MentorHelpSystem _mentorHelp = default!;

    public override string Command => "mentorsay";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player is not { } player)
        {
            shell.WriteError(Loc.GetString("shell-cannot-run-command-from-server"));
            return;
        }

        _mentorHelp.SendFromChat(player, string.Join(" ", args));
    }
}
