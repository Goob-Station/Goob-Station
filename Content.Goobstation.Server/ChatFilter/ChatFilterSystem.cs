using System.Net.Http;
using System.Threading.Tasks;
using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Common.Chat;
using Content.Server.Chat.Managers;
using Content.Server.Discord;
using Content.Server.GameTicking;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.GameTicking;
using Robust.Shared.Configuration;

namespace Content.Goobstation.Server.ChatFilter;

public sealed partial class ChatFilterSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private DiscordWebhook _discord = default!;
    [Dependency] private GameTicker _ticker = default!;

    private const int MaxWebhookMessageLength = 1500;
    private const int WebhookColor = 0xE74C3C;

    private readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
        MaxResponseContentBufferSize = 4 * 1024 * 1024,
    };

    private ChatFilterMatcher? _matcher;
    private WebhookData? _webhook;
    private string _webhookUrl = string.Empty;
    private bool _enabled;
    private bool _downloadFailed;
    private int _downloadId;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, GoobCVars.ChatFilterEnabled, OnEnabledChanged, true);
        Subs.CVar(_cfg, GoobCVars.ChatFilterLists, _ => ReloadLists());
        Subs.CVar(_cfg, GoobCVars.ChatFilterDiscordWebhook, OnWebhookChanged, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _downloadId++;
        _http.Dispose();
    }

    [SubscribeLocalEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        if (_downloadFailed)
            ReloadLists();
    }

    [SubscribeLocalEvent]
    private void OnPlayerChatMessage(ref PlayerChatMessageEvent args)
    {
        if (!_enabled || _matcher == null || !_matcher.TryMatch(args.Message, out var match))
            return;

        var character = args.Player.AttachedEntity is { } entity && Exists(entity)
            ? Name(entity)
            : Loc.GetString("chat-filter-no-character");

        var channel = args.Channel;
        if (channel == nameof(InGameICChatType.Speak)
            && args.Message.Length > 0
            && args.Message[0] is SharedChatSystem.RadioCommonPrefix
                or SharedChatSystem.RadioChannelPrefix
                or SharedChatSystem.RadioChannelAltPrefix)
            channel = "Radio";

        _chat.SendAdminAlert(Loc.GetString("chat-filter-admin-alert",
            ("username", args.Player.Name),
            ("character", character),
            ("channel", channel),
            ("match", match),
            ("message", args.Message)));

        SendWebhook(args.Player.Name, character, channel, match, args.Message);
    }

    private void OnEnabledChanged(bool enabled)
    {
        _enabled = enabled;
        ReloadLists();
    }

    private void OnWebhookChanged(string url)
    {
        _webhookUrl = url;
        _webhook = null;

        if (string.IsNullOrWhiteSpace(url))
            return;

        _discord.TryGetWebhook(url, data =>
        {
            if (_webhookUrl == url)
                _webhook = data;
        });
    }

    private async void ReloadLists()
    {
        var id = ++_downloadId;
        if (!_enabled)
            return;

        var urls = SplitCVar(_cfg.GetCVar(GoobCVars.ChatFilterLists));
        var downloads = new List<Task<string?>>();
        foreach (var url in urls)
        {
            downloads.Add(DownloadList(url));
        }

        var results = await Task.WhenAll(downloads);
        if (id != _downloadId)
            return;

        _downloadFailed = false;
        var entries = new List<string>();
        foreach (var result in results)
        {
            if (result == null)
            {
                _downloadFailed = true;
                continue;
            }

            entries.AddRange(result.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        }

        _matcher = new ChatFilterMatcher(entries);
        Log.Info($"Chat filter loaded {_matcher.Count} words and phrases.");
    }

    private async Task<string?> DownloadList(string url)
    {
        try
        {
            return await _http.GetStringAsync(url);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to download chat filter list {url}, retrying next round:\n{e}");
            return null;
        }
    }

    private async void SendWebhook(string username, string character, string channel, string match, string message)
    {
        if (_webhook is not { } webhook)
            return;

        try
        {
            if (message.Length > MaxWebhookMessageLength)
                message = message[..MaxWebhookMessageLength];

            var embed = new WebhookEmbed
            {
                Title = Loc.GetString("chat-filter-discord-title"),
                Description = $"```\n{StripBackticks(message)}\n```",
                Color = WebhookColor,
                Fields = new List<WebhookEmbedField>
                {
                    CreateField("chat-filter-discord-username", $"`{StripBackticks(username)}`"),
                    CreateField("chat-filter-discord-character", $"`{StripBackticks(character)}`"),
                    CreateField("chat-filter-discord-channel", channel),
                    CreateField("chat-filter-discord-match", $"`{match}`"),
                    CreateField("chat-filter-discord-time", $"<t:{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}:F>"),
                },
                Footer = new WebhookEmbedFooter
                {
                    Text = Loc.GetString("chat-filter-discord-footer",
                        ("server", _cfg.GetCVar(CCVars.AdminLogsServerName)),
                        ("round", _ticker.RoundId.ToString())),
                },
            };

            var payload = new WebhookPayload { Embeds = new List<WebhookEmbed> { embed } };
            await _discord.CreateMessage(webhook.ToIdentifier(), payload);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to send chat filter webhook:\n{e}");
        }
    }

    private WebhookEmbedField CreateField(string name, string value)
    {
        return new WebhookEmbedField { Name = Loc.GetString(name), Value = value };
    }

    private static string[] SplitCVar(string value)
    {
        return value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }

    private static string StripBackticks(string text)
    {
        return text.Replace('`', '\'');
    }
}
