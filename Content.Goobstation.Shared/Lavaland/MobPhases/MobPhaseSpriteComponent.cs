using Robust.Shared.GameStates;
using Robust.Shared.Utility;
using System.Numerics;

namespace Content.Goobstation.Shared.Lavaland.MobPhases;

/// <summary>
/// Changes sprite layers when a mob enters a phase.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class MobPhaseSpriteComponent : Component
{
    /// <summary>
    /// Layer changes applied while the mob is in the phase.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<int, List<MobPhaseSpriteLayer>> Phases;

    /// <summary>
    /// Layer changes applied while the mob transitions into the phase for animations when dying or switching phases.
    /// </summary>
    [DataField]
    public Dictionary<int, List<MobPhaseSpriteLayer>> Transitions = new();

    public int? AppliedPhase;
    public bool AppliedTransitioning;
}

[DataDefinition]
public sealed partial class MobPhaseSpriteLayer
{
    [DataField]
    public int Layer;

    /// <summary>
    /// RSI to switch the layer to. Set the state too if you set this.
    /// </summary>
    [DataField]
    public ResPath? Rsi;

    [DataField]
    public string? State;

    /// <summary>
    /// Layer offset.
    /// </summary>
    [DataField]
    public Vector2? Offset;

    [DataField]
    public Vector2? Scale;

    [DataField]
    public Color? Color;

    [DataField]
    public bool? Visible;

    /// <summary>
    /// Restarts the state animation from the first frame.
    /// </summary>
    [DataField]
    public bool RestartAnimation = true;
}
