using System.Numerics;
using Content.Client.Light.Components;
using Content.Client.Light.EntitySystems;
using Content.Goobstation.Shared.Despawn;
using Content.Shared.Light.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Map;

namespace Content.Goobstation.Client.Light;

public sealed partial class LightToggleFadeSystem : EntitySystem
{
    [Dependency] private LightBehaviorSystem _behaviour = default!;
    [Dependency] private PointLightSystem _light = default!;

    private const float FadeTime = 0.15f;
    private const float MaxStep = 0.05f;

    private Dictionary<EntityUid, bool> _previous = new();
    private Dictionary<EntityUid, bool> _current = new();

    private readonly Dictionary<EntityUid, Rise> _rising = new();
    private readonly Dictionary<EntityUid, Fall> _falling = new();
    private readonly HashSet<EntityUid> _ghosts = new();
    private readonly List<(EntityUid Uid, bool Enabled)> _toggled = new();
    private readonly List<EntityUid> _finished = new();
    private bool _ticked;

    public override void Initialize()
    {
        base.Initialize();
        UpdatesOutsidePrediction = true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _ticked = true;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_ticked)
        {
            _ticked = false;
            StartFades();
        }

        var step = MathF.Min(frameTime, MaxStep) / FadeTime;
        UpdateRising(step);
        UpdateFalling(step);
    }

    private void StartFades()
    {
        FindToggled();
        foreach (var (uid, enabled) in _toggled)
        {
            if (enabled)
                FadeIn(uid);
            else
                FadeOut(uid);
        }
    }

    private void FindToggled()
    {
        _toggled.Clear();
        _current.Clear();

        var query = AllEntityQuery<PointLightComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var light, out var xform))
        {
            if (xform.MapID == MapId.Nullspace || _ghosts.Contains(uid))
                continue;

            _current[uid] = light.Enabled;
            if (_previous.TryGetValue(uid, out var enabled) && enabled != light.Enabled)
                _toggled.Add((uid, light.Enabled));
        }

        (_previous, _current) = (_current, _previous);
    }

    private void FadeIn(EntityUid uid)
    {
        var level = StopFalling(uid);
        if (!CanFade(uid) || !TryComp(uid, out PointLightComponent? light))
            return;

        _rising[uid] = new Rise { Energy = light.Energy, Written = light.Energy, Level = level };
    }

    private void FadeOut(EntityUid uid)
    {
        var level = 1f;
        if (_rising.Remove(uid, out var rise))
        {
            level = rise.Level;
            _light.SetEnergy(uid, rise.Energy);
        }

        StopFalling(uid);
        if (!CanFade(uid) || !TryComp(uid, out PointLightComponent? light) || light.ContainerOccluded)
            return;

        var ghost = Spawn(null, new EntityCoordinates(uid, Vector2.Zero));
        var copy = CopyComp(uid, ghost, light);
        _light.SetEnergy(ghost, light.Energy * level, copy);
        _light.SetEnabled(ghost, true, copy);

        _ghosts.Add(ghost);
        _falling[uid] = new Fall { Ghost = ghost, Energy = light.Energy, Level = level };
    }

    private bool CanFade(EntityUid uid)
    {
        return !HasComp<LightFadeComponent>(uid)
            && !HasComp<DespawnFadeComponent>(uid)
            && !HasComp<RotatingLightComponent>(uid)
            && !(TryComp(uid, out LightBehaviourComponent? behaviour) && _behaviour.HasRunningBehaviours((uid, behaviour)));
    }

    private void UpdateRising(float step)
    {
        _finished.Clear();
        foreach (var (uid, rise) in _rising)
        {
            if (!TryComp(uid, out PointLightComponent? light))
            {
                _finished.Add(uid);
                continue;
            }

            if (!MathHelper.CloseToPercent(light.Energy, rise.Written))
                rise.Energy = light.Energy;

            rise.Level = MathF.Min(1f, rise.Level + step);
            rise.Written = rise.Energy * rise.Level;
            _light.SetEnergy(uid, rise.Written, light);

            if (rise.Level >= 1f || !CanFade(uid))
                _finished.Add(uid);
        }

        foreach (var uid in _finished)
        {
            if (_rising.Remove(uid, out var rise) && rise.Level < 1f && Exists(uid))
                _light.SetEnergy(uid, rise.Energy);
        }
    }

    private void UpdateFalling(float step)
    {
        _finished.Clear();
        foreach (var (uid, fall) in _falling)
        {
            fall.Level -= step;
            if (fall.Level <= 0f || !Exists(uid) || !Exists(fall.Ghost))
                _finished.Add(uid);
            else
                _light.SetEnergy(fall.Ghost, fall.Energy * fall.Level);
        }

        foreach (var uid in _finished)
        {
            StopFalling(uid);
        }
    }

    private float StopFalling(EntityUid uid)
    {
        if (!_falling.Remove(uid, out var fall))
            return 0f;

        _ghosts.Remove(fall.Ghost);
        if (Exists(fall.Ghost))
            QueueDel(fall.Ghost);

        return MathF.Max(fall.Level, 0f);
    }

    private sealed class Rise
    {
        public float Energy;
        public float Written;
        public float Level;
    }

    private sealed class Fall
    {
        public EntityUid Ghost;
        public float Energy;
        public float Level;
    }
}
