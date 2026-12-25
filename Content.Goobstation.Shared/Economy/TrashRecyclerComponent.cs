using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Economy;

[RegisterComponent]
public sealed partial class TrashRecyclerComponent : Component
{
    [DataField]
    public int PayPerItem = 1;

    [DataField]
    public ProtoId<TagPrototype> TrashTag = "Trash";

    [DataField]
    public SoundSpecifier RecycleSound = new SoundPathSpecifier("/Audio/Effects/trashbag1.ogg");
}

[Serializable, NetSerializable]
public enum TrashRecyclerUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class TrashRecyclerBuiState(int credit, int payPerItem) : BoundUserInterfaceState
{
    public readonly int Credit = credit;
    public readonly int PayPerItem = payPerItem;
}

[Serializable, NetSerializable]
public sealed class TrashRecyclerDepositMessage : BoundUserInterfaceMessage;
