namespace Content.Goobstation.Common.Economy;

[ByRefEvent]
public record struct NanoChatMoneySendEvent(EntityUid Actor, EntityUid SenderCard, uint SenderNumber, uint RecipientNumber, int Amount, int TransferId = 0);

[ByRefEvent]
public record struct NanoChatMoneyResolveEvent(EntityUid Actor, EntityUid Card, uint CardNumber, int TransferId, bool Accept, bool Resolved = false, bool Cancelled = false);
