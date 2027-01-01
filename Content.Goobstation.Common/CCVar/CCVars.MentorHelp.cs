using Robust.Shared.Configuration;

namespace Content.Goobstation.Common.CCVar;

public sealed partial class GoobCVars
{
    public static readonly CVarDef<float> MentorHelpRateLimitPeriod =
        CVarDef.Create("mentor_help.rate_limit_period", 2f, CVar.SERVERONLY);

    public static readonly CVarDef<int> MentorHelpRateLimitCount =
        CVarDef.Create("mentor_help.rate_limit_count", 10, CVar.SERVERONLY);

    public static readonly CVarDef<int> MentorHelpMaxMessageLength =
        CVarDef.Create("mentor_help.max_message_length", 1000, CVar.SERVERONLY);

    public static readonly CVarDef<float> MentorHelpDisconnectTimeout =
        CVarDef.Create("mentor_help.disconnect_timeout", 300f, CVar.SERVERONLY);

    public static readonly CVarDef<string> MentorHologramChassis =
        CVarDef.Create("mentor_help.hologram_chassis", "Repairbot", CVar.CLIENT | CVar.REPLICATED | CVar.ARCHIVE);
}
