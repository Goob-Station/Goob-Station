using System.Linq;
using Content.Goobstation.Server.StationEvents.Components;
using Content.Server.Antag.Components;
using Content.Server.Ghost.Roles.Components;
using Content.Server.GameTicking;
using Content.Server.Voting;
using Content.Server.Voting.Managers;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Prometheus;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.StationEvents.GameDirector;

public sealed partial class GameDirectorSystem
{
    [Dependency] private IVoteManager _voteManager = default!;

    private static readonly Gauge RoundFeedbackGauge = Metrics.CreateGauge(
        "game_director_round_feedback",
        "Votes per option in the end-of-round feedback votes for the last director round.",
        "vote",
        "option");

    private static readonly string[] PacingOptions =
    {
        "great",
        "good",
        "okay",
        "bad",
        "awful",
        "unsure",
    };

    private static readonly string[] AntagOptions =
    {
        "too-many",
        "right",
        "too-few",
        "wrong-kind",
        "unsure",
    };

    private void OnRunLevelChanged(GameRunLevelChangedEvent args)
    {
        if (args.New != GameRunLevel.PostRound)
            return;

        var query = QueryActiveRules();
        if (!query.MoveNext(out _, out _, out var scheduler, out _) || !scheduler.FeedbackVote)
            return;

        var context = $"round {GameTicker.RoundId} ({GameTicker.CurrentPreset?.ID ?? "Unknown"}, {scheduler.CurrentStoryName.Id ?? NoStoryLabel})";
        var director = DirectorSpawnSummary(scheduler);
        var antagTitle = Loc.GetString("director-feedback-antags-title") + "\n" + (director.Count == 0
            ? Loc.GetString("director-feedback-antags-none")
            : Loc.GetString("director-feedback-antags-spawned", ("antags", string.Join(", ", director.Select(d => $"{d.Name} x{d.Count}")))));

        var log = $"director sent {(director.Count == 0 ? "none" : string.Join(", ", director.Select(d => $"{d.Rule} {d.Count}")))}; all antags {AntagSummary(scheduler)}";

        StartFeedbackVote(scheduler, "pacing", PacingOptions, context, null, Loc.GetString("director-feedback-pacing-title"));
        StartFeedbackVote(scheduler, "antags", AntagOptions, context, log, antagTitle);
    }

    private void StartFeedbackVote(GameDirectorComponent scheduler, string vote, string[] keys, string context, string? extra, string title)
    {
        var options = new VoteOptions
        {
            Title = title,
            InitiatorText = Loc.GetString("director-feedback-initiator"),
            Duration = scheduler.FeedbackVoteDuration,
            DisplayVotes = false,
        };

        for (var i = 0; i < keys.Length; i++)
            options.Options.Add((Loc.GetString($"director-feedback-{vote}-{keys[i]}"), i));

        var handle = _voteManager.CreateVote(options);
        handle.OnFinished += (_, finished) => LogFeedback(vote, keys, context, extra, finished.Votes);
    }

    private void LogFeedback(string vote, string[] keys, string context, string? extra, List<int> votes)
    {
        foreach (var labels in RoundFeedbackGauge.GetAllLabelValues().Where(l => l[0] == vote).ToList())
            RoundFeedbackGauge.RemoveLabelled(labels);

        var parts = new List<string>();
        for (var i = 0; i < keys.Length && i < votes.Count; i++)
        {
            parts.Add($"{keys[i]} {votes[i]}");
            RoundFeedbackGauge.WithLabels(vote, keys[i]).Set(votes[i]);
        }

        var message = $"Round {vote} feedback for {context}: {string.Join(", ", parts)} ({votes.Sum()} votes)";
        if (extra != null)
            message += $". {extra}";

        LogMessage(message, false);
    }

    private List<(string Rule, string Name, int Count)> DirectorSpawnSummary(GameDirectorComponent scheduler)
    {
        var counts = new Dictionary<string, int>();
        foreach (var purchase in scheduler.Purchases)
        {
            var count = TryComp<AntagSelectionComponent>(purchase.Rule, out var selection)
                ? selection.AssignedMinds.Count
                : purchase.Count;

            if (count > 0)
                counts[purchase.Proto] = counts.GetValueOrDefault(purchase.Proto) + count;
        }

        return counts
            .OrderByDescending(c => c.Value)
            .Select(c => (c.Key, AntagDisplayName(c.Key), c.Value))
            .ToList();
    }

    private string AntagDisplayName(string rule)
    {
        if (_prototypeManager.TryIndex<EntityPrototype>(rule, out var proto)
            && proto.TryComp<AntagSelectionComponent>(out var selection, _factory)
            && selection.Definitions.Count > 0)
        {
            var def = selection.Definitions[0];
            if (def.PrefRoles.Count > 0 && _prototypeManager.TryIndex(def.PrefRoles[0], out var antag) && antag.Name != "")
                return Loc.GetString(antag.Name);

            if (def.SpawnerPrototype is { } spawner
                && _prototypeManager.TryIndex(spawner, out var spawnerProto)
                && spawnerProto.TryComp<GhostRoleComponent>(out var role, _factory)
                && role.RoleName != "")
                return Loc.GetString(role.RoleName);
        }

        var name = rule;
        foreach (var suffix in new[] { "Midround", "Spawn" })
        {
            if (name.EndsWith(suffix) && name.Length > suffix.Length)
                name = name[..^suffix.Length];
        }

        return System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
    }

    private string AntagSummary(GameDirectorComponent scheduler)
    {
        var table = _prototypeManager.Index(scheduler.ThreatTable);
        var counts = new Dictionary<string, int>();
        var rules = EntityQueryEnumerator<AntagSelectionComponent, GameRuleComponent, MetaDataComponent>();
        while (rules.MoveNext(out _, out var selection, out _, out var meta))
        {
            if (meta.EntityPrototype is not { } proto
                || selection.AssignedMinds.Count == 0
                || RuleThreat(table, proto.ID) <= 0)
                continue;

            counts[proto.ID] = counts.GetValueOrDefault(proto.ID) + selection.AssignedMinds.Count;
        }

        return counts.Count == 0
            ? "none"
            : string.Join(", ", counts.OrderByDescending(c => c.Value).Select(c => $"{c.Key} {c.Value}"));
    }
}
