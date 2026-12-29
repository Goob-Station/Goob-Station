using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.CheckPulse;

[Serializable, NetSerializable]
public sealed partial class CheckPulseDoAfterEvent : SimpleDoAfterEvent;
