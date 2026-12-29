using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Washing;

[RegisterComponent, NetworkedComponent]
public sealed partial class WashingSinkComponent : Component
{
    [DataField]
    public TimeSpan HandsDelay = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan FaceDelay = TimeSpan.FromSeconds(2.5);

    [DataField]
    public TimeSpan ItemDelay = TimeSpan.FromSeconds(2);

    [DataField]
    public SoundSpecifier WashSound = new SoundPathSpecifier("/Audio/Effects/Fluids/watersplash.ogg", AudioParams.Default.WithVolume(-4f).WithVariation(0.1f));
}

[Serializable, NetSerializable]
public sealed partial class SinkWashHandsDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class SinkWashFaceDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class SinkWashItemDoAfterEvent : SimpleDoAfterEvent;
