using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.MobSpeech;

/// <summary>
/// Raised on a mob to make it speak about a topic. About is the entity the line is about, available as $target in the line.
/// </summary>
[ByRefEvent]
public record struct MobSpeechTopicEvent(ProtoId<MobSpeechTopicPrototype> Topic, EntityUid? About = null);
