using Content.Server.Database;
using Content.Shared.Database;

namespace Content.Server.Administration.Managers;

public sealed partial class BanManager
{
    private static string FormatScopeSuffix(BanDef ban)
    {
        return ban.Scopes.IsEmpty
            ? string.Empty
            : $" {Loc.GetString("ban-scope-only", ("scope", BanScopeDef.Format(ban.Scopes)))}";
    }
}
