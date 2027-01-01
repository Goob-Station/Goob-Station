using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared.Mobs.Systems;
using Robust.Client.Graphics;
using Robust.Client.Player;

namespace Content.Goobstation.Client.Medical;

public sealed partial class BrainOxygenOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    private const float ClearLevel = 0.9f;
    private const float GreyLevel = 0.2f;
    private const float FadePerSecond = 0.5f;

    private BrainOxygenOverlay _overlay = default!;
    private bool _shown;

    public override void Initialize()
    {
        base.Initialize();
        _overlay = new BrainOxygenOverlay();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlays.RemoveOverlay(_overlay);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var target = GetIntensity();
        var step = FadePerSecond * frameTime;
        _overlay.Intensity += Math.Clamp(target - _overlay.Intensity, -step, step);
        _overlay.Eye = CompOrNull<EyeComponent>(_player.LocalEntity)?.Eye;

        var show = _overlay.Intensity > 0f;
        if (show == _shown)
            return;

        _shown = show;
        if (show)
            _overlays.AddOverlay(_overlay);
        else
            _overlays.RemoveOverlay(_overlay);
    }

    private float GetIntensity()
    {
        if (_player.LocalEntity is not { } player
            || !TryComp(player, out BrainOxygenComponent? brain)
            || _mobState.IsDead(player))
            return 0f;

        return Math.Clamp((ClearLevel - brain.Level) / (ClearLevel - GreyLevel), 0f, 1f);
    }
}
