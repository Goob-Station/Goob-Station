using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.MobSpeech;

/// <summary>
/// Something a mob can talk about.
/// </summary>
[Prototype]
public sealed partial class MobSpeechTopicPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;
}
