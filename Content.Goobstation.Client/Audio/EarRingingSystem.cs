using System.Numerics;
using Content.Goobstation.Client.Audio.Propagation;
using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Common.Explosion;
using Content.Shared.Explosion.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Client.Audio;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Audio;

public sealed partial class EarRingingSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SoundPropagationSystem _propagation = default!;

    private static readonly SoundSpecifier RingSound =
        new SoundPathSpecifier("/Audio/_Goobstation/Effects/Concussion/ear_ring.ogg");

    private const float MaxMuffling = 6f;
    private const float FullIntensity = 5f;
    private const float InsideMinStrength = 0.3f;
    private const float OutsideMaxStrength = 0.35f;
    private const float OutsideReach = 3f;
    private const float MinStrength = 0.08f;
    private const float RingGain = 0.125f;
    private const float SilentGain = 0.0001f;

    private EntityUid? _target;
    private EntityUid? _ring;
    private TimeSpan _start;
    private float _strength;
    private float _volume;

    public float Current { get; private set; }

    public override void Initialize()
    {
        base.Initialize();

        UpdatesOutsidePrediction = true;
        UpdatesAfter.Add(typeof(AudioSystem));
        Subs.CVar(_cfg, GoobCVars.EarRingVolume, value => _volume = value, true);
    }

    [SubscribeLocalEvent]
    private void OnExplosionUpdated(Entity<ExplosionVisualsComponent> ent, ref ExplosionVisualsUpdatedEvent args)
    {
        if (_player.LocalEntity is not { } player || !CanHear(player))
            return;

        Ring(player, GetStrength(player, ent.Comp));
    }

    public void Ring(EntityUid player, float strength)
    {
        if (strength < MinStrength || _target == player && strength <= Current)
            return;

        _target = player;
        _strength = strength;
        _start = _timing.RealTime;
        Current = strength;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_target == null)
            return;

        var hold = 1f + 3f * _strength;
        var fade = 4f + 10f * _strength;
        var elapsed = (float) (_timing.RealTime - _start).TotalSeconds;
        Current = _strength * Math.Clamp(1f - (elapsed - hold) / fade, 0f, 1f);

        if (Current <= 0f || _target != _player.LocalEntity || !CanHear(_target.Value))
        {
            Stop();
            return;
        }

        _propagation.ExtraOcclusion = Current * MaxMuffling;

        if (!TryComp(_ring, out AudioComponent? audio))
        {
            var loop = AudioParams.Default.WithLoop(true).WithVolume(SharedAudioSystem.GainToVolume(SilentGain));
            var ring = _audio.PlayGlobal(RingSound, Filter.Local(), false, loop);
            _ring = ring?.Entity;
            audio = ring?.Component;
        }

        if (audio != null)
            audio.Volume = SharedAudioSystem.GainToVolume(MathF.Max(Current * RingGain * _volume, SilentGain));
    }

    private bool CanHear(EntityUid uid)
    {
        return HasComp<MobStateComponent>(uid) && !_mobState.IsDead(uid);
    }

    private float GetStrength(EntityUid player, ExplosionVisualsComponent blast)
    {
        var xform = Transform(player);
        if (xform.MapID != blast.Epicenter.MapId)
            return 0f;

        if (xform.GridUid is { } gridUid
            && TryComp(gridUid, out MapGridComponent? grid)
            && blast.Tiles.TryGetValue(gridUid, out var waves))
        {
            var tile = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
            foreach (var (iteration, tiles) in waves)
            {
                if (iteration < blast.Intensity.Count && tiles.Contains(tile))
                    return Math.Clamp(blast.Intensity[iteration] / FullIntensity, InsideMinStrength, 1f);
            }
        }

        var distance = Vector2.Distance(_transform.GetWorldPosition(xform), blast.Epicenter.Position);
        var reach = blast.Intensity.Count + OutsideReach;
        return OutsideMaxStrength * MathF.Max(1f - distance / reach, 0f);
    }

    private void Stop()
    {
        if (_ring is { } ring && Exists(ring))
            QueueDel(ring);

        _ring = null;
        _target = null;
        _strength = 0f;
        Current = 0f;
        _propagation.ExtraOcclusion = 0f;
    }
}
