using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.PAI;

public sealed partial class PaiToggleHoloformActionEvent : InstantActionEvent;

public sealed partial class PaiChooseChassisActionEvent : InstantActionEvent;

public sealed partial class PaiReadDirectivesActionEvent : InstantActionEvent;

public sealed partial class PaiToggleRestActionEvent : InstantActionEvent;

public sealed partial class PaiOpenManifestActionEvent : InstantActionEvent;

public sealed partial class PaiHostScanActionEvent : InstantActionEvent;

public sealed partial class PaiToggleLightActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class PaiWriggleFreeDoAfterEvent : SimpleDoAfterEvent;
