namespace Content.Goobstation.Shared.Lavaland.Audio;

/// <summary>
/// Raised on the local client when boss music starts, so ambient music can be disabled.
/// </summary>
[ByRefEvent]
public record struct BossMusicStartedEvent;
