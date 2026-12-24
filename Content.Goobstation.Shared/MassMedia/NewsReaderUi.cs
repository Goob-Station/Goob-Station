using Content.Shared.CartridgeLoader.Cartridges;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.MassMedia;

[Serializable, NetSerializable]
public enum NewsReaderUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class NewsReaderActionMessage(NewsReaderUiAction action) : BoundUserInterfaceMessage
{
    public readonly NewsReaderUiAction Action = action;
}
