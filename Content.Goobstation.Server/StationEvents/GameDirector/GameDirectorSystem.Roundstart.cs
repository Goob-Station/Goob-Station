using System.Linq;
using Content.Goobstation.Server.StationEvents.Components;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Goobstation.Server.StationEvents.GameDirector;

public sealed partial class GameDirectorSystem
{
    private void PlanRoundstart(GameDirectorComponent scheduler, StoryPrototype story, int players)
    {
        scheduler.RoundstartPopulation = players;
        var scale = story.RoundstartThreat * scheduler.RoundstartThreatScale;
        if (scale <= 0 || story.Roundstart.Count == 0)
        {
            LogMessage($"No roundstart antags for {story.ID}");
            return;
        }

        var budget = MathF.Max(scheduler.ThreatPerPlayer * StoryThreat(scheduler, story) * scale * players, scheduler.MinRoundstartThreat);
        var remaining = budget;
        var chosen = new List<EntProtoId>();
        var now = _timing.CurTime;

        for (var i = 0; i < story.Roundstart.Count; i++)
        {
            var slot = story.Roundstart[i];
            if (!_random.Prob(slot.Prob))
                continue;

            var slotBudget = slot.Share is { } share
                ? MathF.Min(budget * share, remaining)
                : remaining;

            var picks = RoundstartPicks(scheduler, slot.Pool, chosen, slotBudget, players);
            if (picks.Count == 0)
                continue;

            var picked = PickWeighted(picks, p => p.Score);
            StartPurchase(scheduler, picked, true, now);
            chosen.Add(picked.Proto);
            remaining -= picked.Count * picked.Threat;
            RoundstartAntagsSelectedTotal.WithLabels(picked.Proto).Set(picked.Count);
            LogMessage($"Roundstart antag chosen: {picked.Proto} x{picked.Count} " +
                       $"({picked.Count * picked.Threat:F1} of {budget:F1} threat for {players} players)");
        }
    }

    private List<AntagPick> RoundstartPicks(GameDirectorComponent scheduler,
        ProtoId<AntagPoolPrototype> pool,
        List<EntProtoId> chosen,
        float budget,
        int players)
    {
        var picks = new List<AntagPick>();
        foreach (var entry in _prototypeManager.Index(pool).Rules)
        {
            if (chosen.Contains(entry.Id)
                || !_prototypeManager.TryIndex(entry.Id, out var proto)
                || !CompatibleWith(entry.Id, chosen)
                || proto.TryComp<GameRuleComponent>(out var gameRule, _factory) && gameRule.MinPlayers > players)
                continue;

            if (EvaluateAntag(scheduler, proto, entry, budget, players, int.MaxValue, false) is { } pick)
                picks.Add(pick);
        }

        return picks;
    }

    private bool CanFillRoundstart(GameDirectorComponent scheduler, EntProtoId rule, List<ICommonSession> pool, int ready)
    {
        if (!_prototypeManager.TryIndex(rule, out var proto)
            || proto.TryComp<GameRuleComponent>(out var gameRule, _factory) && ready < gameRule.MinPlayers * scheduler.MinReadyShare)
            return false;

        return !proto.TryComp<AntagSelectionComponent>(out var selection, _factory)
               || selection.Definitions.Any(def => !def.PickPlayer
                                                   || pool.Any(session => _antagSelection.ValidAntagPreference(session, def.PrefRoles)
                                                                          || _antagSelection.ValidAntagPreference(session, def.FallbackRoles)));
    }

    private void ReplaceUnfillable(GameDirectorComponent scheduler, List<ICommonSession> pool, int ready)
    {
        foreach (var purchase in scheduler.Purchases.Where(p => p.Roundstart).ToList())
        {
            if (CanFillRoundstart(scheduler, purchase.Proto, pool, ready))
                continue;

            GameTicker.EndGameRule(purchase.Rule);
            RemComp<DelayedStartRuleComponent>(purchase.Rule);
            scheduler.Purchases.Remove(purchase);
            RoundstartAntagsSelectedTotal.WithLabels(purchase.Proto).Set(0);

            var chosen = scheduler.Purchases.Where(p => p.Roundstart).Select(p => p.Proto).ToList();
            var picks = RoundstartPicks(scheduler, scheduler.RoundstartFallback, chosen, purchase.Count * purchase.Threat, scheduler.RoundstartPopulation)
                .Where(p => CanFillRoundstart(scheduler, p.Proto, pool, ready))
                .ToList();

            if (picks.Count == 0)
            {
                LogMessage($"Roundstart antag {purchase.Proto} x{purchase.Count} dropped, {ready} ready players can't fill it");
                continue;
            }

            var picked = PickWeighted(picks, p => p.Score);
            GameTicker.StartGameRule(StartPurchase(scheduler, picked, true, _timing.CurTime));
            RoundstartAntagsSelectedTotal.WithLabels(picked.Proto).Set(picked.Count);
            LogMessage($"Roundstart antag {purchase.Proto} x{purchase.Count} replaced with {picked.Proto} x{picked.Count}, " +
                       $"{ready} ready players can't fill it");
        }
    }

    private void OnRulePlayerSpawning(RulePlayerSpawningEvent args)
    {
        var ready = args.PlayerPool.Count + _event.PlayerCountBias;
        if (ready <= 0)
            return;

        var schedulers = new List<GameDirectorComponent>();
        var query = QueryActiveRules();
        while (query.MoveNext(out _, out _, out var active, out _))
            schedulers.Add(active);

        foreach (var scheduler in schedulers)
        {
            ReplaceUnfillable(scheduler, args.PlayerPool, ready);

            var purchases = scheduler.Purchases
                .Where(p => p.Roundstart && HasComp<AntagSelectionComponent>(p.Rule))
                .ToList();

            var total = purchases.Sum(p => p.Count);
            var cap = Math.Max(1, (int) MathF.Floor(ready * scheduler.MaxRoundstartAntagShare));
            if (total <= cap)
                continue;

            var scale = (float) cap / total;
            foreach (var purchase in purchases)
            {
                var count = Math.Clamp((int) MathF.Round(purchase.Count * scale), purchase.MinCount, purchase.MaxCount);
                if (count == purchase.Count)
                    continue;

                ApplyAntagCount((purchase.Rule, Comp<AntagSelectionComponent>(purchase.Rule)), count);
                RoundstartAntagsSelectedTotal.WithLabels(purchase.Proto).Set(count);
                LogMessage($"Roundstart antag {purchase.Proto} capped from x{purchase.Count} to x{count} for {ready} ready players", false);
                purchase.Count = count;
            }
        }
    }
}
