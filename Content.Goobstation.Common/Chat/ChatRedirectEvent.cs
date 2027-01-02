using Robust.Shared.Player;

namespace Content.Goobstation.Common.Chat;

[ByRefEvent]
public record struct ChatRedirectEvent(ICommonSession? Player, string Message, bool Emote, bool Handled = false);
