using Robust.Shared.Configuration;

namespace Content.Goobstation.Common.CCVar;

public sealed partial class GoobCVars
{
    /// <summary>
    ///     Alerts admins when a player's message contains a filtered word.
    /// </summary>
    public static readonly CVarDef<bool> ChatFilterEnabled =
        CVarDef.Create("chat_filter.enabled", true, CVar.SERVERONLY);

    /// <summary>
    ///     Comma-separated URLs of plain text word lists, one word or phrase per line.
    /// </summary>
    public static readonly CVarDef<string> ChatFilterLists =
        CVarDef.Create("chat_filter.lists",
            "https://raw.githubusercontent.com/Goob-Station/Profanity-List/main/en.txt," +
            "https://raw.githubusercontent.com/Goob-Station/Profanity-List/main/ru.txt",
            CVar.SERVERONLY);

    /// <summary>
    ///     Discord webhook that filtered messages are logged to, set to empty to disable.
    /// </summary>
    public static readonly CVarDef<string> ChatFilterDiscordWebhook =
        CVarDef.Create("chat_filter.discord_webhook", "", CVar.SERVERONLY | CVar.CONFIDENTIAL);
}
