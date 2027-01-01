using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared.CCVar;
using Content.Shared.Mobs.Systems;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Medical;

public sealed partial class ConcussionVisualsSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    private const float StrengthCurve = 0.6f;
    private const float FadeSpeed = 2f;
    private const float ImpactFade = 0.8f;
    private const float MinVisible = 0.01f;

    private ConcussionOverlay _overlay = default!;
    private EntityUid? _viewer;

    public override void Initialize()
    {
        base.Initialize();

        _overlay = new ConcussionOverlay(EntityManager, _player, _proto);
        Subs.CVar(_cfg, CCVars.ReducedMotion, value => _overlay.ReducedMotion = value, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlays.RemoveOverlay(_overlay);
    }

    public void Hit()
    {
        _overlay.Impact = 1f;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var target = GetTargetStrength();
        if (_viewer != _player.LocalEntity)
        {
            _viewer = _player.LocalEntity;
            _overlay.Strength = target;
            _overlay.Impact = 0f;
        }

        _overlay.Strength += (target - _overlay.Strength) * Math.Min(1f, FadeSpeed * frameTime);
        _overlay.Impact = Math.Max(0f, _overlay.Impact - ImpactFade * frameTime);

        var visible = _overlay.Strength > MinVisible || _overlay.Impact > MinVisible;
        if (visible == _overlays.HasOverlay<ConcussionOverlay>())
            return;

        if (visible)
            _overlays.AddOverlay(_overlay);
        else
            _overlays.RemoveOverlay(_overlay);
    }

    private float GetTargetStrength()
    {
        if (_player.LocalEntity is not { } player
            || !TryComp<ConcussedComponent>(player, out var concussed)
            || _mobState.IsDead(player))
            return 0f;

        return MathF.Pow(Math.Clamp(concussed.Level / ConcussedComponent.MaxLevel, 0f, 1f), StrengthCurve);
    }
}
