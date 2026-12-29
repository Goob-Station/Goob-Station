using Content.Goobstation.Shared.Emoting.Contagion;
using Content.Server.Chat.Systems;
using Content.Shared.Bed.Sleep;
using Content.Shared.Chat.Prototypes;
using Content.Shared.EntityEffects;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.IdentityManagement.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Emoting.Contagion;

public sealed partial class EmoteContagionSystem : EntityEffectSystem<MobStateComponent, SpreadEmote>
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly HashSet<Entity<MobStateComponent>> _nearby = new();
    private readonly List<(EntityUid Uid, ProtoId<EmotePrototype> Emote)> _due = new();

    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<SpreadEmote> args)
    {
        var effect = args.Effect;
        var now = _timing.CurTime;

        var contagion = EnsureComp<EmoteContagionComponent>(entity);
        if (!contagion.ImmuneUntil.TryGetValue(effect.Emote, out var until) || until <= now)
            contagion.ImmuneUntil[effect.Emote] = now + effect.Cooldown;

        if (effect.RequireVisibleMouth && IsMouthHidden(entity))
            return;

        if (!_proto.Resolve(effect.Emote, out var emote))
            return;

        var range = HasComp<ActorComponent>(entity) ? effect.Range : effect.MindlessRange;
        var sourceCoords = _transform.GetMapCoordinates(entity);

        _nearby.Clear();
        _lookup.GetEntitiesInRange(sourceCoords, range, _nearby);
        foreach (var other in _nearby)
        {
            if (other.Owner == entity.Owner || !CanCatch(other, entity, effect.Emote, emote, range, now))
                continue;

            var otherCoords = _transform.GetMapCoordinates(other);
            var delta = otherCoords.Position - sourceCoords.Position;
            var tiles = (int) MathF.Round(MathF.Max(MathF.Abs(delta.X), MathF.Abs(delta.Y)));

            if (!_random.Prob(Math.Clamp(effect.BaseChance - effect.ChanceDecayPerTile * tiles, 0f, 1f)))
                continue;

            var delay = _random.Next(effect.MinDelayPerTile, effect.MaxDelayPerTile) * Math.Max(tiles, 1);
            EnsureComp<EmoteContagionComponent>(other).Queued.Add((effect.Emote, now + delay));
        }
    }

    private bool CanCatch(EntityUid uid, EntityUid source, ProtoId<EmotePrototype> emoteId, EmotePrototype emote, float range, TimeSpan now)
    {
        if (_mobState.IsIncapacitated(uid) || HasComp<SleepingComponent>(uid))
            return false;

        if (TryComp<EmoteContagionComponent>(uid, out var contagion)
            && (contagion.ImmuneUntil.TryGetValue(emoteId, out var until) && until > now || contagion.Queued.Exists(q => q.Emote == emoteId)))
            return false;

        if (TryComp<BlindableComponent>(uid, out var blindable) && blindable.IsBlind)
            return false;

        return _chat.AllowedToUseEmote(uid, emote) && _examine.InRangeUnOccluded(uid, source, range + 0.5f);
    }

    private bool IsMouthHidden(EntityUid uid)
    {
        var ev = new SeeIdentityAttemptEvent();
        RaiseLocalEvent(uid, ev);
        return (ev.TotalCoverage & IdentityBlockerCoverage.MOUTH) != 0;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        _due.Clear();
        var query = EntityQueryEnumerator<EmoteContagionComponent>();
        while (query.MoveNext(out var uid, out var contagion))
        {
            var dueBefore = _due.Count;
            for (var i = contagion.Queued.Count - 1; i >= 0; i--)
            {
                var (emote, at) = contagion.Queued[i];
                if (at > now)
                    continue;

                contagion.Queued.RemoveAt(i);
                _due.Add((uid, emote));
            }

            if (contagion.Queued.Count > 0 || _due.Count > dueBefore)
                continue;

            var expired = true;
            foreach (var until in contagion.ImmuneUntil.Values)
            {
                if (until > now)
                {
                    expired = false;
                    break;
                }
            }

            if (expired)
                RemCompDeferred<EmoteContagionComponent>(uid);
        }

        foreach (var (uid, emote) in _due)
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (TryComp<EmoteContagionComponent>(uid, out var contagion)
                && contagion.ImmuneUntil.TryGetValue(emote, out var until)
                && until > now)
                continue;

            _chat.TryEmoteWithChat(uid, emote);
        }
    }
}
