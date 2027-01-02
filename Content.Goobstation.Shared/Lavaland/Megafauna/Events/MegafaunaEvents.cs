using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Lavaland.Megafauna.Events;

/// <summary>
/// Raised when boss is fully defeated.
/// </summary>
public sealed class MegafaunaKilledEvent : EntityEventArgs;

/// <summary>
/// Raised when MegafaunaAi becomes active and starts calculating logic
/// </summary>
public sealed class MegafaunaStartupEvent : EntityEventArgs;

/// <summary>
/// Raised when boss doesn't die but for any reason deactivates.
/// </summary>
public sealed class MegafaunaShutdownEvent : EntityEventArgs;
