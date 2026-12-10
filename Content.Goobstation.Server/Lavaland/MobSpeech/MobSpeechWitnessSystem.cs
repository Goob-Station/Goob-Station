using Content.Goobstation.Shared.MobSpeech;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.Lavaland.MobSpeech;

/// <summary>
/// /// <summary>
/// Mobs with MobSpeechComponent use this to check for events happening near them and respond appropriately.
/// </summary>
public sealed partial class MobSpeechWitnessSystem : EntitySystem
{
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedTransformSystem _xform = default!;

    [SubscribeLocalEvent]
    private void OnStateChanged(MobStateChangedEvent args)
    {
        if (!HasComp<ActorComponent>(args.Target)) return;

        switch (args.NewMobState)
        {
            case MobState.Critical:
                SpeakTopicNearby(args.Target, MobSpeechTopics.WitnessCrit);
                break;
            case MobState.Dead:
                SpeakTopicNearby(args.Target, MobSpeechTopics.WitnessDeath);
                break;
        }
    }

    private void SpeakTopicNearby(EntityUid about, ProtoId<MobSpeechTopicPrototype> topic)
    {
        var coords = Transform(about).Coordinates;
        var query = EntityQueryEnumerator<MobSpeechComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (uid == about || _mobState.IsDead(uid) || !_xform.InRange(coords, xform.Coordinates, comp.WitnessRange)) continue;

            var ev = new MobSpeechTopicEvent(topic, about);
            RaiseLocalEvent(uid, ref ev);
        }
    }
}
