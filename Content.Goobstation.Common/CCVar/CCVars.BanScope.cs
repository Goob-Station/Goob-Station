using Robust.Shared.Configuration;

namespace Content.Goobstation.Common.CCVar;

public sealed partial class GoobCVars
{
    /// <summary>
    ///     Comma-separated tags this server has. Bans scoped to any of these tags apply here.
    /// </summary>
    public static readonly CVarDef<string> BanServerTags =
        CVarDef.Create("ban.server_tags", "", CVar.SERVERONLY);

    /// <summary>
    ///     Comma-separated tags admins can scope bans to, including tags only other servers have.
    /// </summary>
    public static readonly CVarDef<string> BanKnownTags =
        CVarDef.Create("ban.known_tags", "", CVar.SERVERONLY);
}
