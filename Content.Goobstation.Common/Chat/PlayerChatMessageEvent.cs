using Robust.Shared.Player;

namespace Content.Goobstation.Common.Chat;

[ByRefEvent]
public readonly record struct PlayerChatMessageEvent(ICommonSession Player, string Channel, string Message);
