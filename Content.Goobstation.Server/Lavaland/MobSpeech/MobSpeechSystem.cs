using Content.Goobstation.Shared.Lavaland.MobPhases;
using Content.Goobstation.Shared.MobSpeech;
using Content.Server.Chat.Systems;
using Content.Shared.Chat;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Lavaland.MobSpeech;

public sealed partial class MobSpeechSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<MobSpeechComponent> ent, ref ComponentStartup args)
    {
        for (var i = 0; i < ent.Comp.Sequences.Count; i++)
        {
            ent.Comp.SequenceStates.Add(new MobSpeechSequenceState());
        }

        ScheduleIdle(ent);
    }

    [SubscribeLocalEvent]
    private void OnTopic(Entity<MobSpeechComponent> ent, ref MobSpeechTopicEvent args)
    {
        TrySpeakTopic(ent, args.Topic, args.About);
    }

    [SubscribeLocalEvent]
    private void OnPhaseChanged(Entity<MobSpeechComponent> ent, ref MobPhaseChangedEvent args)
    {
        if (ent.Comp.PhaseChangeTopic is not { } topic) return;

        ScheduleIdle(ent);
        TrySpeakTopic(ent, topic);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MobSpeechComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_mobState.IsDead(uid)) continue;

            UpdateIdle((uid, comp));
            UpdateSequences((uid, comp));
        }
    }

    /// <summary>
    /// Makes the mob speak a random line of the topic, if it has one that passes its phase, chance and cooldown.
    /// </summary>
    public bool TrySpeakTopic(Entity<MobSpeechComponent> ent, ProtoId<MobSpeechTopicPrototype> topic, EntityUid? about = null)
    {
        if (_timing.CurTime < ent.Comp.NextAnySpeech) return false;

        if (ent.Comp.TopicCooldowns.TryGetValue(topic, out var until) && _timing.CurTime < until) return false;

        if (!ent.Comp.Topics.TryGetValue(topic, out var entries) || !TryPickEntry(ent, entries, out var entry)) return false;

        if (!_random.Prob(entry.Chance)) return false;

        ent.Comp.TopicCooldowns[topic] = _timing.CurTime + TimeSpan.FromSeconds(entry.Cooldown);
        Speak(ent, _random.Pick(entry.Lines), about);
        return true;
    }

    private void UpdateIdle(Entity<MobSpeechComponent> ent)
    {
        if (ent.Comp.IdleTopic is not { } topic || _timing.CurTime < ent.Comp.NextIdle) return;

        ScheduleIdle(ent);
        TrySpeakTopic(ent, topic);
    }

    private void ScheduleIdle(Entity<MobSpeechComponent> ent)
    {
        ent.Comp.NextIdle = _timing.CurTime + TimeSpan.FromSeconds(_random.NextFloat(ent.Comp.MinIdleDelay, ent.Comp.MaxIdleDelay));
    }

    private void UpdateSequences(Entity<MobSpeechComponent> ent)
    {
        if (_timing.CurTime < ent.Comp.NextSequenceCheck) return;

        ent.Comp.NextSequenceCheck = _timing.CurTime + TimeSpan.FromSeconds(ent.Comp.SequenceCheckInterval);

        for (var i = 0; i < ent.Comp.Sequences.Count; i++)
        {
            UpdateSequence(ent, ent.Comp.Sequences[i], ent.Comp.SequenceStates[i]);
        }
    }

    private void UpdateSequence(Entity<MobSpeechComponent> ent, MobSpeechSequence sequence, MobSpeechSequenceState state)
    {
        if (state.Done || sequence.Lines.Count == 0) return;

        if (!PhaseAllowed(ent, sequence.Phases) || !HasPlayerNearby(ent, sequence.Range))
        {
            state.Active = false;
            return;
        }

        if (!state.Active)
        {
            state.Active = true;
            state.Resuming = state.Index > 0;
            state.NextLine = _timing.CurTime + TimeSpan.FromSeconds(sequence.StartDelay);
            return;
        }

        if (_timing.CurTime < state.NextLine || _timing.CurTime < ent.Comp.NextAnySpeech) return;

        state.NextLine = _timing.CurTime + TimeSpan.FromSeconds(sequence.LineDelay);

        if (state.Resuming)
        {
            state.Resuming = false;

            if (sequence.ResumeLines.Count > 0)
            {
                Speak(ent, _random.Pick(sequence.ResumeLines), null);
                return;
            }
        }

        Speak(ent, sequence.Lines[state.Index], null);
        state.Index++;

        if (state.Index < sequence.Lines.Count) return;

        state.Index = 0;
        state.Done = !sequence.Repeat;
    }

    private bool TryPickEntry(EntityUid uid, List<MobSpeechLines> entries, out MobSpeechLines entry)
    {
        var valid = new List<MobSpeechLines>();
        foreach (var candidate in entries)
        {
            if (PhaseAllowed(uid, candidate.Phases))
            {
                valid.Add(candidate);
            }
        }

        if (valid.Count == 0)
        {
            entry = default!;
            return false;
        }

        entry = _random.Pick(valid);
        return true;
    }

    private bool PhaseAllowed(EntityUid uid, List<int> phases)
    {
        if (phases.Count == 0) return true;

        return TryComp(uid, out MobPhasesComponent? mobPhases) && phases.Contains(mobPhases.CurrentPhase);
    }

    private bool HasPlayerNearby(EntityUid uid, float range)
    {
        var coords = Transform(uid).Coordinates;
        foreach (var player in _lookup.GetEntitiesInRange<ActorComponent>(coords, range, LookupFlags.Dynamic))
        {
            if (!_mobState.IsDead(player)) return true;
        }

        return false;
    }

    private void Speak(Entity<MobSpeechComponent> ent, LocId line, EntityUid? about)
    {
        var message = about is { } target ? Loc.GetString(line, ("target", Identity.Entity(target, EntityManager))) : Loc.GetString(line);

        _chat.TrySendInGameICMessage(ent, message, InGameICChatType.Speak, false);
        ent.Comp.NextAnySpeech = _timing.CurTime + TimeSpan.FromSeconds(ent.Comp.MinSpeechGap);
    }
}
