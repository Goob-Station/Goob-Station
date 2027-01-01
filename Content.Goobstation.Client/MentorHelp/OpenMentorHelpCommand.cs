using Content.Goobstation.Client.MentorHelp.UI;
using Content.Shared.Administration;
using Robust.Client.UserInterface;
using Robust.Shared.Console;

namespace Content.Goobstation.Client.MentorHelp;

[AnyCommand]
public sealed partial class OpenMentorHelpCommand : LocalizedCommands
{
    [Dependency] private IUserInterfaceManager _ui = default!;

    public override string Command => "openmentorhelp";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        _ui.GetUIController<MentorHelpUIController>().ToggleWindow();
    }
}
