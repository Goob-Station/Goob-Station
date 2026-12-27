namespace Content.Goobstation.Server.Silicon.Bots;

[Serializable, DataDefinition]
public sealed partial class HygienebotTargetFoundEvent : EntityEventArgs;

[Serializable, DataDefinition]
public sealed partial class HygienebotChaseEvent : EntityEventArgs;

[Serializable, DataDefinition]
public sealed partial class HygienebotWashEvent : EntityEventArgs;
