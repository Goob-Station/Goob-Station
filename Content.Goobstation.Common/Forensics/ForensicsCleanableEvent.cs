namespace Content.Goobstation.Common.Forensics;

[ByRefEvent]
public record struct ForensicsCleanableEvent(bool Cleanable = false);
