using System.Linq;
using System.Threading.Tasks;
using Content.Goobstation.Common.CCVar;
using Content.Server.Administration.Managers;
using Content.Server.Database;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Robust.Shared.Configuration;
using Robust.Shared.Console;

namespace Content.Server._Goobstation.Administration;

public sealed class BanScopeManager
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IServerDbManager _db = default!;
    [Dependency] private readonly ILogManager _log = default!;

    private const string ServerPrefix = "server:";
    private const string TagPrefix = "tag:";

    public void Initialize()
    {
        var known = ParseTags(_cfg.GetCVar(GoobCVars.BanKnownTags));
        foreach (var tag in ParseTags(_cfg.GetCVar(GoobCVars.BanServerTags)).Except(known))
        {
            _log.GetSawmill("admin.ban_scope")
                .Warning($"Server tag '{tag}' is missing from {GoobCVars.BanKnownTags.Name}. Check it for typos.");
        }
    }

    public bool AppliesHere(BanDef ban)
    {
        if (ban.Scopes.IsEmpty)
            return true;

        var server = _cfg.GetCVar(CCVars.AdminLogsServerName);
        var tags = ParseTags(_cfg.GetCVar(GoobCVars.BanServerTags));

        return ban.Scopes.Any(scope => scope.Type switch
        {
            BanScopeType.Server => scope.Value == server,
            BanScopeType.Tag => tags.Contains(scope.Value),
            _ => false,
        });
    }

    public string[] GetSelectableTags()
    {
        return ParseTags(_cfg.GetCVar(GoobCVars.BanKnownTags))
            .Union(ParseTags(_cfg.GetCVar(GoobCVars.BanServerTags)))
            .Order()
            .ToArray();
    }

    public async Task<string[]> GetSelectableServers()
    {
        return (await _db.GetServerNamesAsync()).ToArray();
    }

    /// <summary>
    /// Adds scopes to a ban, rejecting unknown servers and tags.
    /// </summary>
    /// <returns>Null on success, otherwise a message describing the problem.</returns>
    public async Task<string?> TryAddScopes(CreateBanInfo info, IReadOnlyCollection<BanScopeDef> scopes)
    {
        if (scopes.Count == 0)
            return Loc.GetString("ban-scope-error-empty");

        var tags = GetSelectableTags();
        var servers = await GetSelectableServers();
        var resolved = new List<BanScopeDef>();

        foreach (var scope in scopes)
        {
            var options = scope.Type == BanScopeType.Tag ? tags : servers;
            var match = options.FirstOrDefault(o => o == scope.Value)
                        ?? options.FirstOrDefault(o => o.Equals(scope.Value, StringComparison.OrdinalIgnoreCase));

            if (match == null)
                return Loc.GetString("ban-scope-error-unknown", ("scope", scope.Value));

            resolved.Add(scope with { Value = match });
        }

        info.WithScopes(resolved);
        return null;
    }

    /// <summary>
    /// Applies the optional scope argument of a ban command.
    /// </summary>
    /// <returns>False if the ban should not be placed.</returns>
    public async Task<bool> TryAddScopeArgument(IConsoleShell shell, CreateBanInfo info, string? argument)
    {
        if (argument == null)
            return true;

        var scopes = new List<BanScopeDef>();
        foreach (var entry in argument.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (entry.StartsWith(TagPrefix, StringComparison.OrdinalIgnoreCase))
            {
                scopes.Add(new BanScopeDef(BanScopeType.Tag, entry[TagPrefix.Length..].Trim()));
            }
            else if (entry.StartsWith(ServerPrefix, StringComparison.OrdinalIgnoreCase))
            {
                scopes.Add(new BanScopeDef(BanScopeType.Server, entry[ServerPrefix.Length..].Trim()));
            }
            else
            {
                shell.WriteError(Loc.GetString("ban-scope-error-format", ("scope", entry)));
                return false;
            }
        }

        if (await TryAddScopes(info, scopes) is not { } error)
            return true;

        shell.WriteError(error);
        return false;
    }

    public CompletionResult GetCompletion()
    {
        var options = GetSelectableTags()
            .Select(tag => TagPrefix + tag)
            .Append(ServerPrefix + _cfg.GetCVar(CCVars.AdminLogsServerName));

        return CompletionResult.FromHintOptions(options, Loc.GetString("ban-scope-hint"));
    }

    private static HashSet<string> ParseTags(string tags)
    {
        return tags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(tag => tag.ToLowerInvariant())
            .ToHashSet();
    }
}
