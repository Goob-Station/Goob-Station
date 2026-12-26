using Robust.Shared.Configuration;

namespace Content.Goobstation.Common.CCVar;

[CVarDefs]
public sealed partial class GoobCVars
{
    /// <summary>
    ///     Whether pipes will unanchor on ANY conflicting connection. May break maps.
    ///     If false, allows you to stack pipes as long as new directions are added (i.e. in a new pipe rotation, layer or multi-Z link), otherwise unanchoring them.
    /// </summary>
    public static readonly CVarDef<bool> StrictPipeStacking =
        CVarDef.Create("atmos.strict_pipe_stacking", false, CVar.SERVERONLY);

    /// <summary>
    ///     If an object's mass is below this number, then this number is used in place of mass to determine whether air pressure can throw an object.
    ///     This has nothing to do with throwing force, only acting as a way of reducing the odds of tiny 5 gram objects from being yeeted by people's breath
    /// </summary>
    /// <remarks>
    ///     If you are reading this because you want to change it, consider looking into why almost every item in the game weighs only 5 grams
    ///     And maybe do your part to fix that? :)
    /// </remarks>
    public static readonly CVarDef<float> SpaceWindMinimumCalculatedMass =
        CVarDef.Create("atmos.space_wind_minimum_calculated_mass", 10f, CVar.SERVERONLY);

    /// <summary>
    /// 	Calculated as 1/Mass, where Mass is the physics.Mass of the desired threshold.
    /// 	If an object's inverse mass is lower than this, it is capped at this. Basically, an upper limit to how heavy an object can be before it stops resisting space wind more.
    /// </summary>
    public static readonly CVarDef<float> SpaceWindMaximumCalculatedInverseMass =
        CVarDef.Create("atmos.space_wind_maximum_calculated_inverse_mass", 0.04f, CVar.SERVERONLY);

    /// <summary>
    /// Increases default airflow calculations to O(n^2) complexity, for use with heavy space wind optimizations. Potato servers BEWARE
    /// This solves the problem of objects being trapped in an infinite loop of slamming into a wall repeatedly.
    /// </summary>
    public static readonly CVarDef<bool> MonstermosUseExpensiveAirflow =
        CVarDef.Create("atmos.mmos_expensive_airflow", true, CVar.SERVERONLY);

    /// <summary>
    ///     A multiplier on the amount of force applied to Humanoid entities, as tracked by HumanoidAppearanceComponent
    ///     This multiplier is added after all other checks are made, and applies to both throwing force, and how easy it is for an entity to be thrown.
    /// </summary>
    public static readonly CVarDef<float> AtmosHumanoidThrowMultiplier =
        CVarDef.Create("atmos.humanoid_throw_multiplier", 2f, CVar.SERVERONLY);

    /// <summary>
    ///     Taken as the cube of a tile's mass, this acts as a minimum threshold of mass for which air pressure calculates whether or not to rip a tile from the floor
    ///     This should be set by default to the cube of the game's lowest mass tile as defined in their prototypes, but can be increased for server performance reasons
    /// </summary>
    public static readonly CVarDef<float> MonstermosRipTilesMinimumPressure =
        CVarDef.Create("atmos.monstermos_rip_tiles_min_pressure", 7500f, CVar.SERVERONLY);

    /// <summary>
    ///     Taken after the minimum pressure is checked, the effective pressure is multiplied by this amount.
    ///		This allows server hosts to finely tune how likely floor tiles are to be ripped apart by air pressure
    /// </summary>
    public static readonly CVarDef<float> MonstermosRipTilesPressureOffset =
        CVarDef.Create("atmos.monstermos_rip_tiles_pressure_offset", 0.44f, CVar.SERVERONLY);

    /// <summary>
    ///     Indicates how much players are required for the round to be considered lowpop.
    ///     Used for dynamic gamemode.
    /// </summary>
    public static readonly CVarDef<float> LowpopThreshold =
        CVarDef.Create("game.players.lowpop_threshold", 15f, CVar.SERVERONLY);

    /// <summary>
    ///     Indicates how much players are required for the round to be considered highpop.
    ///     Used for dynamic gamemode.
    /// </summary>
    public static readonly CVarDef<float> HighpopThreshold =
        CVarDef.Create("game.players.highpop_threshold", 50f, CVar.SERVERONLY);

    public static readonly CVarDef<bool> RemoveClumsyOnAntag =
        CVarDef.Create("game.antag.gain.remove_clumsy", false, CVar.SERVERONLY);

    public static readonly CVarDef<string> DisabledGamePresets =
        CVarDef.Create("game.disabled_presets", "", CVar.SERVERONLY);

    public static readonly CVarDef<string> PresetRoundCooldowns =
        CVarDef.Create("game.preset_round_cooldowns", "", CVar.SERVERONLY);

    /// <summary>
    ///     Is ore silo enabled.
    /// </summary>
    public static readonly CVarDef<bool> SiloEnabled =
        CVarDef.Create("goob.silo_enabled", true, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    ///     Set a max drunk time in seconds to prevent permanent drunkeness.
    /// </summary>
    public static readonly CVarDef<float> MaxDrunkTime =
        CVarDef.Create("goob.max_drunk_time", 1500f, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Whether the no EORG popup is enabled.
    /// </summary>
    public static readonly CVarDef<bool> RoundEndNoEorgPopup =
        CVarDef.Create("game.round_end_eorg_popup_enabled", false, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// How long until the next EORG popup can be shown after previous one.
    /// </summary>
    public static readonly CVarDef<int> AskRoundEndNoEorgPopup =
        CVarDef.Create("game.ask_read_end_eorg_popup", 14, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Set the last shown of EORG popup to client current time.
    /// </summary>
    public static readonly CVarDef<string> LastReadRoundEndNoEorgPopup =
        CVarDef.Create("game.last_read_end_eorg_popup_time", "", CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<bool> RoundIntroEnabled =
        CVarDef.Create("game.round_intro", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// How long to display the EORG popup for.
    /// </summary>
    public static readonly CVarDef<float> RoundEndNoEorgPopupTime =
        CVarDef.Create("game.round_end_eorg_popup_time", 5f, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    ///     DEBUG Cvar - Should pathfinding be disabled globally. For SpawnAndDirty cause we need the mem.
    /// </summary>
    public static readonly CVarDef<bool> DisablePathfinding =
        CVarDef.Create("goob.disable_pathfinding", false, CVar.SERVER | CVar.SERVERONLY);


    #region Player Listener

    /// <summary>
    ///     Is sprint enabled.
    /// </summary>
    public static readonly CVarDef<bool> ToggleSprint =
        CVarDef.Create("control.toggle_sprint", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    ///     Enable Dorm Notifier
    /// </summary>
    public static readonly CVarDef<bool> DormNotifier =
        CVarDef.Create("dorm_notifier.enable", true, CVar.SERVER);

    /// <summary>
    ///     Check for dorm activity every X amount of ticks
    ///     Default is 10.
    /// </summary>
    public static readonly CVarDef<int> DormNotifierFrequency =
        CVarDef.Create("dorm_notifier.frequency", 10, CVar.SERVER);

    /// <summary>
    ///     Time given to be found to be engaging in dorm activity
    ///     Default is 180.
    /// </summary>
    public static readonly CVarDef<int> DormNotifierPresenceTimeout =
        CVarDef.Create("dorm_notifier.timeout", 180, CVar.SERVER, "Mark as condemned if present near a dorm marker for more than X amount of seconds.");

    /// <summary>
    ///     Time given to be found engaging in dorm activity if any of the sinners are nude
    ///     Default if 60.
    /// </summary>
    public static readonly CVarDef<int> DormNotifierPresenceTimeoutNude =
        CVarDef.Create("dorm_notifier.timeout_nude", 60, CVar.SERVER, "Mark as condemned if present near a dorm marker for more than X amount of seconds while being nude.");

    /// <summary>
    ///     Broadcast to all players that a player has ragequit.
    /// </summary>
    public static readonly CVarDef<bool> PlayerRageQuitNotify =
        CVarDef.Create("ragequit.notify", true, CVar.SERVERONLY);

    /// <summary>
    ///     Time between being eligible for a "rage quit" after reaching a damage threshold.
    ///     Default is 5f.
    /// </summary>
    public static readonly CVarDef<float> PlayerRageQuitTimeThreshold =
        CVarDef.Create("ragequit.threshold", 30f, CVar.SERVERONLY);

    /// <summary>
    ///     Log ragequits to a discord webhook, set to empty to disable.
    /// </summary>
    public static readonly CVarDef<string> PlayerRageQuitDiscordWebhook =
        CVarDef.Create("ragequit.discord_webhook", "", CVar.SERVERONLY | CVar.CONFIDENTIAL);

    #endregion PlayerListener

    #region Discord AHelp Reply System

    /// <summary>
    ///     If an admin replies to users from discord, should it use their discord role color? (if applicable)
    ///     Overrides DiscordReplyColor and AdminBwoinkColor.
    /// </summary>
    public static readonly CVarDef<bool> UseDiscordRoleColor =
        CVarDef.Create("admin.use_discord_role_color", true, CVar.SERVERONLY);

    /// <summary>
    ///     If an admin replies to users from discord, should it use their discord role name? (if applicable)
    /// </summary>
    public static readonly CVarDef<bool> UseDiscordRoleName =
        CVarDef.Create("admin.use_discord_role_name", true, CVar.SERVERONLY);

    /// <summary>
    ///     The text before an admin's name when replying from discord to indicate they're speaking from discord.
    /// </summary>
    public static readonly CVarDef<string> DiscordReplyPrefix =
        CVarDef.Create("admin.discord_reply_prefix", "(DISCORD) ", CVar.SERVERONLY);

    /// <summary>
    ///     The color of the names of admins. This is the fallback color for admins.
    /// </summary>
    public static readonly CVarDef<string> AdminBwoinkColor =
        CVarDef.Create("admin.admin_bwoink_color", "red", CVar.SERVERONLY);

    /// <summary>
    ///     The color of the names of admins who reply from discord. Leave empty to disable.
    ///     Overrides AdminBwoinkColor.
    /// </summary>
    public static readonly CVarDef<string> DiscordReplyColor =
        CVarDef.Create("admin.discord_reply_color", string.Empty, CVar.SERVERONLY);

    /// <summary>
    ///     Use the admin's Admin OOC color in bwoinks.
    ///     If either the ooc color or this is not set, uses the admin.admin_bwoink_color value.
    /// </summary>
    public static readonly CVarDef<bool> UseAdminOOCColorInBwoinks =
        CVarDef.Create("admin.bwoink_use_admin_ooc_color", true, CVar.SERVERONLY);

    /// <summary>
    ///     Discord Webhook for the station report
    /// </summary>
    public static readonly CVarDef<string> StationReportDiscordWebHook =
        CVarDef.Create("stationreport.discord_webhook", "", CVar.SERVERONLY | CVar.CONFIDENTIAL);

    #endregion

    /// <summary>
    ///     Goobstation: The amount of time between NPC Silicons draining their battery in seconds.
    /// </summary>
    public static readonly CVarDef<float> SiliconNpcUpdateTime =
        CVarDef.Create("silicon.npcupdatetime", 1.5f, CVar.SERVERONLY);

    /// <summary>
    ///     Sets the size of the hitbox where projectile/laser will hit any entity regardless of crawling
    /// </summary>
    public static readonly CVarDef<float> CrawlHitzoneSize =
        CVarDef.Create("goob.crawl_hitzone_size", 0.4f, CVar.SERVER | CVar.REPLICATED);

    #region Blob
    public static readonly CVarDef<int> BlobMax =
        CVarDef.Create("blob.max", 3, CVar.SERVERONLY);

    public static readonly CVarDef<int> BlobPlayersPer =
        CVarDef.Create("blob.players_per", 20, CVar.SERVERONLY);

    public static readonly CVarDef<bool> BlobCanGrowInSpace =
        CVarDef.Create("blob.grow_space", true, CVar.SERVER);

    #endregion

    #region Mechs

    /// <summary>
    ///     Whether or not players can use mech guns outside of mechs.
    /// </summary>
    public static readonly CVarDef<bool> MechGunOutsideMech =
        CVarDef.Create("mech.gun_outside_mech", true, CVar.SERVER | CVar.REPLICATED);

    #endregion

    #region RMC

    public static readonly CVarDef<int> RMCPatronLobbyMessageTimeSeconds =
        CVarDef.Create("rmc.patron_lobby_message_time_seconds", 30, CVar.REPLICATED | CVar.SERVER);

    public static readonly CVarDef<int> RMCPatronLobbyMessageInitialDelaySeconds =
        CVarDef.Create("rmc.patron_lobby_message_initial_delay_seconds", 5, CVar.REPLICATED | CVar.SERVER);

    public static readonly CVarDef<string> RMCDiscordAccountLinkingMessageLink =
        CVarDef.Create("rmc.discord_account_linking_message_link", "", CVar.REPLICATED | CVar.SERVER);

    #endregion

    public static readonly CVarDef<string> NewsPinned =
        CVarDef.Create("news.pinned", "", CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE, "Comma-separated newsEntry IDs pinned to the top of the lobby news feed, in order.");

    public static readonly CVarDef<string> NewsRead =
        CVarDef.Create("news.read", "", CVar.CLIENTONLY | CVar.ARCHIVE, "Comma-separated newsEntry IDs this client has opened.");

    public static readonly CVarDef<string> NewsPopupState =
        CVarDef.Create("news.popup_state", "", CVar.CLIENTONLY | CVar.ARCHIVE, "When each news popup was last shown, as id=timestamp pairs separated by semicolons. A value of never means don't show again.");

    public static readonly CVarDef<string> MarkingFavourites =
        CVarDef.Create("humanoid.marking_favourites", "", CVar.CLIENTONLY | CVar.ARCHIVE, "Comma-separated marking IDs starred in the character editor.");

    public static readonly CVarDef<bool> FacialHairMatchesHair =
        CVarDef.Create("humanoid.facial_hair_matches_hair", true, CVar.CLIENTONLY | CVar.ARCHIVE, "Changing hair color in the character editor also recolors facial hair.");

    public static readonly CVarDef<string> WindowTitle =
        CVarDef.Create("goob.window_title", "", CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE, "Shown in the client's window title instead of the hostname when set.");

    #region Xenobiology

    public static readonly CVarDef<float> BreedingInterval =
        CVarDef.Create("xenobiology.breeding.interval", 1f, CVar.REPLICATED | CVar.SERVER);

    #endregion

    #region Goobcoins

    public static readonly CVarDef<int> GoobcoinsPerPlayer =
        CVarDef.Create("servercurrency.per_player", 10, CVar.SERVERONLY);

    public static readonly CVarDef<int> GoobcoinNonAntagMultiplier =
        CVarDef.Create("servercurrency.non_antag_multiplier", 1, CVar.SERVERONLY);

    public static readonly CVarDef<int> GoobcoinServerMultiplier =
        CVarDef.Create("servercurrency.server_multiplier", 1, CVar.SERVERONLY);

    public static readonly CVarDef<int> GoobcoinMinPlayers =
        CVarDef.Create("servercurrency.min_players", 5, CVar.SERVERONLY);

    public static readonly CVarDef<bool> GoobcoinUseLowpopMultiplier =
        CVarDef.Create("servercurrency.use_lowpop_multiplier", true, CVar.SERVERONLY);

    public static readonly CVarDef<double> GoobcoinLowpopMultiplierStrength =
        CVarDef.Create("servercurrency.lowpop_multiplier_strength", 1.0, CVar.SERVERONLY);

    public static readonly CVarDef<bool> GoobcoinUseShortRoundPenalty =
        CVarDef.Create("servercurrency.use_shortround_penalty", true, CVar.SERVERONLY);

    public static readonly CVarDef<int> GoobcoinShortRoundPenaltyTargetMinutes =
        CVarDef.Create("servercurrency.shortround_penalty_target_minutes", 90, CVar.SERVERONLY);

    #endregion

    #region Station Events

    /// <summary>
    /// Makes station event schedulers behave as if time is sped up by this much.
    /// Supported for secret, secret+, and game director.
    /// </summary>
    public static readonly CVarDef<float> StationEventSpeedup =
        CVarDef.Create("stationevents.debug_speedup", 1f, CVar.SERVERONLY);

    /// <summary>
    /// Makes station event schedulers consider the server to have this many extra living players.
    /// Supported for secret+ and game director.
    /// </summary>
    public static readonly CVarDef<int> StationEventPlayerBias =
        CVarDef.Create("stationevents.debug_player_bias", 0, CVar.SERVERONLY);

    #region Game Director

    // also used by secret+
    public static readonly CVarDef<float> MinimumTimeUntilFirstEvent =
        CVarDef.Create("gamedirector.minimumtimeuntilfirstevent", 300f, CVar.SERVERONLY);

    // used by secret+
    public static readonly CVarDef<float> RoundstartChaosScoreMultiplier =
        CVarDef.Create("gamedirector.roundstart_chaos_score_multiplier", 1f, CVar.SERVERONLY);

    public static readonly CVarDef<int> GameDirectorDebugPlayerCount =
        CVarDef.Create("gamedirector.debug_player_count", 80, CVar.SERVERONLY);

    #endregion

    #endregion

    #region Contests System

    /// <summary>
    ///     The MASTER TOGGLE for the entire Contests System.
    ///     ALL CONTESTS BELOW, regardless of type or setting will output 1f when false.
    /// </summary>
    public static readonly CVarDef<bool> DoContestsSystem =
        CVarDef.Create("contests.do_contests_system", true, CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    ///     Contest functions normally include an optional override to bypass the clamp set by max_percentage.
    ///     This CVar disables the bypass when false, forcing all implementations to comply with max_percentage.
    /// </summary>
    public static readonly CVarDef<bool> AllowClampOverride =
        CVarDef.Create("contests.allow_clamp_override", true, CVar.REPLICATED | CVar.SERVER);
    /// <summary>
    ///     Toggles all MassContest functions. All mass contests output 1f when false
    /// </summary>
    public static readonly CVarDef<bool> DoMassContests =
        CVarDef.Create("contests.do_mass_contests", true, CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    ///     Toggles all StaminaContest functions. All stamina contests output 1f when false
    /// </summary>
    public static readonly CVarDef<bool> DoStaminaContests =
        CVarDef.Create("contests.do_stamina_contests", true, CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    ///     Toggles all HealthContest functions. All health contests output 1f when false
    /// </summary>
    public static readonly CVarDef<bool> DoHealthContests =
        CVarDef.Create("contests.do_health_contests", true, CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    ///     Toggles all MindContest functions. All mind contests output 1f when false.
    ///     MindContests are not currently implemented, and are awaiting completion of the Psionic Refactor
    /// </summary>
    public static readonly CVarDef<bool> DoMindContests =
        CVarDef.Create("contests.do_mind_contests", true, CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    ///     The maximum amount that Mass Contests can modify a physics multiplier, given as a +/- percentage
    ///     Default of 0.25f outputs between * 0.75f and 1.25f
    /// </summary>
    public static readonly CVarDef<float> MassContestsMaxPercentage =
        CVarDef.Create("contests.max_percentage", 1f, CVar.REPLICATED | CVar.SERVER);

    #endregion

    #region Shoving - WD Port
    /// <summary>
    /// Shove range multiplier.
    /// </summary>
    public static readonly CVarDef<float> ShoveRange =
        CVarDef.Create("game.shove_range", 0.6f, CVar.SERVER | CVar.ARCHIVE);

    /// <summary>
    /// Shove speed multiplier, does not affect range.
    /// </summary>
    public static readonly CVarDef<float> ShoveSpeed =
        CVarDef.Create("game.shove_speed", 4f, CVar.SERVER | CVar.ARCHIVE);

    /// <summary>
    /// How much should the mass difference affect shove range & speed.
    /// </summary>
    public static readonly CVarDef<float> ShoveMassFactor =
        CVarDef.Create("game.shove_mass_factor", 3f, CVar.SERVER | CVar.ARCHIVE);
    #endregion

    #region Chat

    /// <summary>
    /// Whether or not to log actions in the chat.
    /// </summary>
    public static readonly CVarDef<bool> LogInChat =
        CVarDef.Create("chat.log_in_chat", true, CVar.CLIENT | CVar.ARCHIVE | CVar.REPLICATED);

    /// <summary>
    /// Whether or not to coalesce identical messages in the chat.
    /// </summary>
    public static readonly CVarDef<bool> CoalesceIdenticalMessages =
         CVarDef.Create("chat.coalesce_identical_messages", true, CVar.CLIENT | CVar.ARCHIVE | CVar.CLIENTONLY);

    /// <summary>
    /// Set to true to enable voice barks and disable default speech sounds.
    /// </summary>
    public static readonly CVarDef<bool> BarksEnabled =
        CVarDef.Create("voice.barks_enabled", false, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);

    /// <summary>
    /// Client volume setting for barks.
    /// </summary>
    public static readonly CVarDef<float> BarksVolume =
        CVarDef.Create("voice.barks_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> EventMusicVolume =
        CVarDef.Create("audio.event_music_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    #endregion

    #region Voicechat

    public static readonly CVarDef<bool> VoiceChatEnabled =
        CVarDef.Create("voice.enabled", false, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE, "Whether proximity voice chat is enabled.");

    public static readonly CVarDef<float> VoiceChatRange =
        CVarDef.Create("voice.range", 10f, CVar.SERVER | CVar.REPLICATED, "Distance in tiles at which voice chat fades out completely.");

    public static readonly CVarDef<string> VoiceChatWebSocketBind =
        CVarDef.Create("voice.ws_bind", "127.0.0.1:1213", CVar.SERVERONLY, "Address and port the voice chat WebSocket listens on. Expose it through the reverse proxy in front of the status port at /voice/ws.");

    public static readonly CVarDef<string> VoiceChatTrustedProxies =
        CVarDef.Create("voice.trusted_proxies", "", CVar.SERVERONLY, "Comma-separated proxy IPs whose X-Real-IP and X-Forwarded-For headers are trusted. Loopback and private addresses are always trusted.");

    public static readonly CVarDef<int> VoiceChatMaxConnectionsPerIp =
        CVarDef.Create("voice.max_connections_per_ip", 6, CVar.SERVERONLY, "Maximum simultaneous voice chat connections from one IP address.");

    public static readonly CVarDef<string> VoiceChatPublicUrl =
        CVarDef.Create("voice.public_url", "", CVar.SERVERONLY, "Public URL of the voice chat page, e.g. https://example.com/voice/. Derived from hub.server_url when empty.");

    public static readonly CVarDef<string> VoiceChatWebSocketUrl =
        CVarDef.Create("voice.ws_url", "", CVar.SERVERONLY, "WebSocket URL the voice chat page connects to. Auto-detected by the page when empty.");

    public static readonly CVarDef<bool> VoiceChatRadioEnabled =
        CVarDef.Create("voice.radio_enabled", true, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE, "Whether players can speak over radio channels with voice chat.");

    public static readonly CVarDef<bool> VoiceChatRadioCommon =
        CVarDef.Create("voice.radio_common", false, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE, "Whether voice chat is allowed on the Common radio channel.");

    public static readonly CVarDef<int> VoiceChatBitrate =
        CVarDef.Create("voice.bitrate", 64, CVar.SERVERONLY | CVar.ARCHIVE, "Voice bitrate sent to each client in kbps: 64 (16 kHz, best), 48, 32 (8 kHz), 24 or 16. Lower saves bandwidth at the cost of quality.");

    public static readonly CVarDef<bool> VoiceLogEnabled =
        CVarDef.Create("voice.log_enabled", true, CVar.SERVERONLY | CVar.ARCHIVE, "Whether voice chat audio is recorded to disk for admin review.");

    public static readonly CVarDef<int> VoiceLogRounds =
        CVarDef.Create("voice.log_rounds", 3, CVar.SERVERONLY | CVar.ARCHIVE, "How many rounds of voice chat recordings to keep on disk.");

    public static readonly CVarDef<bool> VoiceChatLobby =
        CVarDef.Create("voice.lobby", true, CVar.SERVERONLY | CVar.ARCHIVE, "Whether players in the lobby can talk to everyone else in the lobby.");

    public static readonly CVarDef<bool> VoiceChatDynamicRange =
        CVarDef.Create("voice.dynamic_range", true, CVar.SERVERONLY | CVar.ARCHIVE, "Whether shouting carries further and whispering stays close, based on each speaker's own normal loudness.");

    public static readonly CVarDef<float> VoiceChatShoutRange =
        CVarDef.Create("voice.shout_range", 15f, CVar.SERVERONLY | CVar.ARCHIVE, "Distance in tiles that shouted voice carries.");

    public static readonly CVarDef<float> VoiceChatWhisperRange =
        CVarDef.Create("voice.whisper_range", 3f, CVar.SERVERONLY | CVar.ARCHIVE, "Distance in tiles that whispered voice carries.");

    public static readonly CVarDef<float> VoiceChatShoutThreshold =
        CVarDef.Create("voice.shout_threshold", 14f, CVar.SERVERONLY | CVar.ARCHIVE, "How many dB above a speaker's normal loudness counts as shouting.");

    public static readonly CVarDef<float> VoiceChatWhisperThreshold =
        CVarDef.Create("voice.whisper_threshold", 5f, CVar.SERVERONLY | CVar.ARCHIVE, "How many dB below a speaker's normal loudness counts as whispering.");

    public static readonly CVarDef<bool> VoiceChatSpeakerList =
        CVarDef.Create("voice.speaker_list", true, CVar.CLIENTONLY | CVar.ARCHIVE, "Show the list of players you can currently hear on voice chat.");

    public static readonly CVarDef<float> VoiceChatRadioVolume =
        CVarDef.Create("voice.radio_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE, "Volume multiplier for voice heard over radio, 0 to 2.");

    public static readonly CVarDef<string> VoiceChatRadioMuted =
        CVarDef.Create("voice.radio_muted", "", CVar.CLIENTONLY | CVar.ARCHIVE, "Comma-separated radio channel IDs whose voice chat you don't want to hear.");

    public static readonly CVarDef<float> VoiceChatVolume =
        CVarDef.Create("voice.volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE, "Voice chat playback volume, 0 to 2.");

    public static readonly CVarDef<bool> VoiceChatHearSelf =
        CVarDef.Create("voice.hear_self", false, CVar.CLIENTONLY | CVar.ARCHIVE, "Play your own voice back to you in game.");

    #endregion

    #region Queue

    /// <summary>
    ///     Controls if the connections queue is enabled
    ///     If enabled plyaers will be added to a queue instead of being kicked after SoftMaxPlayers is reached
    /// </summary>
    public static readonly CVarDef<bool> QueueEnabled =
        CVarDef.Create("queue.enabled", false, CVar.SERVERONLY);

    /// <summary>
    ///     If enabled patrons will be sent to the front of the queue.
    /// </summary>
    public static readonly CVarDef<bool> PatreonSkip =
        CVarDef.Create("queue.patreon_skip", true, CVar.SERVERONLY);

    /// <summary>
    ///     How long in seconds to hold a queue position for a disconnected player.
    ///     If they reconnect within this window, they are placed at the front of the queue.
    /// </summary>
    public static readonly CVarDef<int> QueueReconnectGraceSeconds =
        CVarDef.Create("queue.reconnect_grace_seconds", 120, CVar.SERVERONLY);

    #endregion

    #region Admin Overlay

    /// <summary>
    /// If true, the admin overlay will show the characters name.
    /// </summary>
    public static readonly CVarDef<bool> AdminOverlayShowCharacterName =
        CVarDef.Create("ui.admin_overlay_show_character_name", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// If true, the admin overlay will show their username.
    /// </summary>
    public static readonly CVarDef<bool> AdminOverlayShowUserName =
        CVarDef.Create("ui.admin_overlay_show_user_name", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// If true, the admin overlay will show their job.
    /// </summary>
    public static readonly CVarDef<bool> AdminOverlayShowJob =
        CVarDef.Create("ui.admin_overlay_show_job", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    #endregion

    #region Movement

    public static readonly CVarDef<float> MaxSpeed =
        CVarDef.Create("movement.max_speed", 2.7f, CVar.SERVER | CVar.REPLICATED);

    #endregion

    #region LightDetection

    /// <summary>
    /// Lookup range for LightDetectionSystem to use. Normally should be the same value as the strongest light source.
    /// </summary>
    public static readonly CVarDef<float> LightDetectionRange =
        CVarDef.Create("light.detection_range", 10f, CVar.SERVER);

    /// <summary>
    /// How often will light detection update its value, in seconds.
    /// </summary>
    public static readonly CVarDef<float> LightUpdateFrequency =
        CVarDef.Create("light.detection_update_frequency", 1f, CVar.SERVER);

    /// <summary>
    /// Maximum light level for light detection system to check.
    /// </summary>
    public static readonly CVarDef<float> LightMaximumLevel =
        CVarDef.Create("light.maximum_light_level", 10f, CVar.SERVER);


    #endregion

    # region Explosions

    /// <summary>
    /// Random variation to limb damage on explosion
    /// 0 means no variation - all limbs are damaged the same
    /// </summary>
    public static readonly CVarDef<float> ExplosionLimbDamageVariation =
        CVarDef.Create("explosion.damage_variation", 2f, CVar.SERVERONLY);

    /// <summary>
    /// Multiplier to wounds caused by explosion damage
    /// Applies to Brute and Burn damage
    /// </summary>
    public static readonly CVarDef<float> ExplosionWoundMultiplier =
        CVarDef.Create("explosion.wounding_multiplier", 4f, CVar.SERVERONLY);

    /// <summary>
    /// Explosion damage multiplied on vital parts.
    /// </summary>
    public static readonly CVarDef<float> ExplosionVitalMultiplier =
        CVarDef.Create("explosion.vital_multiplier", 1.5f, CVar.SERVER | CVar.REPLICATED, "Multiplier of explosion damage done on vital parts due to woundmed stuff.");

    /// <summary>
    /// Explosion damage multiplied on non-vital parts.
    /// </summary>
    public static readonly CVarDef<float> ExplosionNonVitalMultiplier =
        CVarDef.Create("explosion.non_vital_multiplier", 1f, CVar.SERVER | CVar.REPLICATED, "Multiplier of explosion damage done on non-vital parts due to woundmed stuff.");

    #endregion

    #region Misc

    /// <summary>
    /// Whether or not to automatically focus the search bar when opening the build menu.
    /// </summary>
    public static readonly CVarDef<bool> AutoFocusSearchOnBuildMenu =
        CVarDef.Create("ui.auto_focus_search_on_build_menu", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// When enabled, action hotbar slots can only be drag-reordered while the actions menu is open.
    /// </summary>
    public static readonly CVarDef<bool> LockActionBarDrag =
        CVarDef.Create("ui.lock_action_bar_drag", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Whether or not to show detailed examine text.
    /// </summary>
    public static readonly CVarDef<bool> DetailedExamine =
        CVarDef.Create("misc.detailed_examine", true, CVar.CLIENT | CVar.ARCHIVE | CVar.REPLICATED);

    /// <summary>
    /// Fire damage
    /// </summary>
    public static readonly CVarDef<int> FireStackHeat =
        CVarDef.Create("misc.fire_stack_heat", 1500, CVar.SERVER);

    /// <summary>
    /// Set to true to enable the dynamic hostname system.
    /// </summary>
    public static readonly CVarDef<bool> UseDynamicHostname =
        CVarDef.Create("hub.use_dynamic_hostname", false, CVar.SERVERONLY);

    /// <summary>
    /// Determines minimum amount of solution you have to step into for footprints to be created.
    /// </summary>
    public static readonly CVarDef<float> MinimumPuddleSizeForFootprints =
        CVarDef.Create("footprints.minimum_puddle_size", 6f, CVar.SERVERONLY);

    /// <summary>
    /// Should heretic ascension ritual be cancelled if heretic hasn't completed their objectives.
    /// </summary>
    public static readonly CVarDef<bool> AscensionRequiresObjectives =
        CVarDef.Create("heretic.ascension_requires_objectives", true, CVar.SERVERONLY);

    /// <summary>
    /// A multiplier for bloodloss damage and heal.
    /// </summary>
    public static readonly CVarDef<float> BleedMultiplier =
        CVarDef.Create("medical.bloodloss_multiplier", 4.0f, CVar.SERVER);

    /// <summary>
    /// Enable admin notification sounds
    /// </summary>
    public static readonly CVarDef<float> AdminNotificationVolume =
        CVarDef.Create("admin.notification_volume", 1f, CVar.CLIENT | CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Whether or not to spawn space whales if the entity is too far away from the station
    /// </summary>
    public static readonly CVarDef<bool> SpaceWhaleSpawn =
        CVarDef.Create("misc.space_whale_spawn", true, CVar.SERVER);

    /// <summary>
    /// The distance to spawn a space whale from the station
    /// </summary>
    public static readonly CVarDef<int> SpaceWhaleSpawnDistance =
        CVarDef.Create("misc.space_whale_spawn_distance", 1965, CVar.SERVER);

    /// <summary>
    /// Whether to play the cool end credits.
    /// </summary>
    public static readonly CVarDef<bool> PlayMovieEndCredits =
        CVarDef.Create("misc.play_credits", true, CVar.ARCHIVE | CVar.CLIENTONLY);

    #endregion
    /// <summary>
    /// Enables or disables contraband icons.
    /// </summary>
    public static readonly CVarDef<bool> ContrabandIconsEnabled =
        CVarDef.Create("contraband.icons_enabled", false, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Controls how often GPS updates.
    /// </summary>
    public static readonly CVarDef<float> GpsUpdateRate =
        CVarDef.Create("gps.update_rate", 1f, CVar.SERVER | CVar.REPLICATED);
    /// <summary>
    /// Enables or disables flip dodging. Flip dodging makes you invincible during flip to projectiles.
    /// </summary>
    public static readonly CVarDef<bool> FlipDodgeEnabled =
        CVarDef.Create("emotes.flip_dodge_enabled", false, CVar.SERVER | CVar.REPLICATED);

    #region Particles

    /// <summary>
    /// Controls particle effect quality.
    /// 0 = Off, 1 = Low, 2 = Medium, 3 = High
    /// Low:    25% of maxCount per emitter
    /// Medium: 50% of maxCount per emitter
    /// High:   100% of maxCount per emitter
    ///
    /// Note: Particles with IgnoreQualitySettings = true always render at full quality.
    /// </summary>
    public static readonly CVarDef<int> ParticleQuality =
        CVarDef.Create("particles.quality", 3, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Maximum total number of live particles allowed on screen at once across all emitters.
    /// Emitters will reduce their emission rate once the budget is exhausted.
    /// Overridden by ParticleQuality presets but can be set manually when quality is High.
    /// </summary>
    public static readonly CVarDef<int> ParticleGlobalBudget =
        CVarDef.Create("particles.global_budget", 8000, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<bool> InteractionParticlesEnabled =
        CVarDef.Create("particles.interaction_enabled", true, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<float> InHandInteractionParticleScale =
        CVarDef.Create("particles.inhand_interaction_scale", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    #endregion

    #region Runechat

    /// <summary>
    /// Whether speech bubbles are drawn SS13 runechat style
    /// </summary>
    public static readonly CVarDef<bool> ChatRunechat =
        CVarDef.Create("chat.runechat", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Point size of normal runechat text.
    /// </summary>
    public static readonly CVarDef<int> ChatRunechatFontSize =
        CVarDef.Create("chat.runechat_font_size", 12, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Multiplier on the runechat text outline thickness.
    /// </summary>
    public static readonly CVarDef<float> ChatRunechatOutlineScale =
        CVarDef.Create("chat.runechat_outline_scale", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    #endregion

    #region Radio Channel Colors

    public static readonly CVarDef<bool> UseCustomRadioChannelColors =
        CVarDef.Create("radio.use_custom_channel_colors", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Per-channel color overrides, formatted as "ChannelId=#RRGGBB;OtherChannel=#RRGGBB".
    /// </summary>
    public static readonly CVarDef<string> RadioChannelColors =
        CVarDef.Create("radio.channel_colors", "", CVar.CLIENTONLY | CVar.ARCHIVE);

    #endregion

    #region Interaction Outline

    public static readonly CVarDef<bool> UseCustomInteractionOutlineColors =
        CVarDef.Create("interaction_outline.use_custom_colors", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<string> ValidInteractionOutlineColor =
        CVarDef.Create("interaction_outline.in_range_color", "#00FF0055", CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<string> InvalidInteractionOutlineColor =
        CVarDef.Create("interaction_outline.out_of_range_color", "#FF000055", CVar.CLIENTONLY | CVar.ARCHIVE);

    #endregion

    #region Gun Prediction

    /// <summary>
    ///     Distance between a projectile and a target's lag-compensated position that counts as a hit.
    ///     Lets players with high ping hit what they actually saw when shooting.
    /// </summary>
    public static readonly CVarDef<float> GunLagCompRange =
        CVarDef.Create("gun.lag_comp_range", 0.6f, CVar.SERVER | CVar.SERVERONLY);

    #endregion

    #region Instruments

    public static readonly CVarDef<int> MidiPlaybackRateLimitCount =
        CVarDef.Create("midi.playback_rate_limit_count", 5, CVar.SERVERONLY);

    public static readonly CVarDef<float> MidiPlaybackRateLimitPeriod =
        CVarDef.Create("midi.playback_rate_limit_period", 15f, CVar.SERVERONLY);

    public static readonly CVarDef<int> MidiPlaybackRateLimitAnnounceAdminsDelay =
        CVarDef.Create("midi.playback_rate_limit_announce_admins_delay", 60, CVar.SERVERONLY);

    #endregion
}
