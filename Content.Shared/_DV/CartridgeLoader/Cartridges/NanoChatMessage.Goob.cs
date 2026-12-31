using Robust.Shared.Serialization;

namespace Content.Shared._DV.CartridgeLoader.Cartridges;

public partial struct NanoChatMessage
{
    public int GoobTransferId;

    public int GoobTransferAmount;

    public NanoChatTransferStatus GoobTransferStatus;
}

[Serializable, NetSerializable]
public enum NanoChatTransferStatus : byte
{
    None,
    Pending,
    Accepted,
    Declined,
    Cancelled,
}
