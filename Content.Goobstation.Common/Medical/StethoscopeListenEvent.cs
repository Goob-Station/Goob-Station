namespace Content.Goobstation.Common.Medical;

[ByRefEvent]
public readonly record struct StethoscopeListenEvent(List<string> Sounds);
