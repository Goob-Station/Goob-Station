using Content.Goobstation.Common.CCVar;
using Robust.Client.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Effects;
using Robust.Shared.Audio.Sources;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Audio.Propagation;

public sealed partial class RoomEchoSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private SoundPropagationSystem _propagation = default!;

    private const float CorridorElongation = 2.4f;
    private const float MaxExposure = 0.5f;
    private const float MaxOcclusion = 2f;
    private const float Hysteresis = 0.15f;
    private const int PruneThreshold = 64;

    private static readonly (float Size, ProtoId<AudioPresetPrototype> Preset)[] Rooms =
    {
        (9f, "SpaceStationCupboard"),
        (20f, "SpaceStationSmallRoom"),
        (55f, "SpaceStationMediumRoom"),
        (110f, "SpaceStationLargeRoom"),
        (190f, "Auditorium"),
        (320f, "Hangar"),
    };

    private static readonly (float Size, ProtoId<AudioPresetPrototype> Preset)[] Corridors =
    {
        (15f, "SpaceStationShortPassage"),
        (60f, "SpaceStationLongPassage"),
        (160f, "SpaceStationHall"),
    };

    private readonly Dictionary<ProtoId<AudioPresetPrototype>, EntityUid> _auxiliaries = new();
    private readonly Dictionary<EntityUid, ProtoId<AudioPresetPrototype>> _applied = new();
    private readonly List<EntityUid> _finished = new();

    private bool _enabled;
    private float _lastSize;
    private ProtoId<AudioPresetPrototype>? _current;

    public override void Initialize()
    {
        base.Initialize();

        UpdatesOutsidePrediction = true;
        UpdatesAfter.Add(typeof(AudioSystem));

        Subs.CVar(_cfg, GoobCVars.RoomEcho, value => _enabled = value, true);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        UpdatePreset();
        if (_current == null && _applied.Count == 0)
            return;

        var query = AllEntityQuery<AudioComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var audio, out var xform))
        {
            if (!CanEcho(audio, xform))
                continue;

            var applied = _applied.TryGetValue(uid, out var existing) ? existing : (ProtoId<AudioPresetPrototype>?) null;
            var wanted = audio.Occlusion <= MaxOcclusion ? _current : null;
            if (wanted == applied)
                continue;

            IAudioSource source = audio;
            if (wanted is { } preset)
            {
                source.SetAuxiliary(GetAuxiliary(preset));
                _applied[uid] = preset;
            }
            else
            {
                source.SetAuxiliary(null);
                _applied.Remove(uid);
            }
        }

        if (_applied.Count > PruneThreshold)
            Prune();
    }

    private void Prune()
    {
        _finished.Clear();
        foreach (var uid in _applied.Keys)
        {
            if (!Exists(uid))
                _finished.Add(uid);
        }

        foreach (var uid in _finished)
        {
            _applied.Remove(uid);
        }
    }

    private static bool CanEcho(AudioComponent audio, TransformComponent xform)
    {
        return !audio.Global
               && audio.Auxiliary == null
               && (audio.Flags & AudioFlags.NoOcclusion) == 0
               && xform.MapID != MapId.Nullspace;
    }

    private void UpdatePreset()
    {
        var room = _propagation.Room;
        if (!_enabled || room.Area == 0 || room.Exposure > MaxExposure)
        {
            _current = null;
            _lastSize = 0f;
            return;
        }

        var size = room.Area * (1f - room.Absorption) * (1f - room.Exposure);
        if (_lastSize > 0f && MathF.Abs(size - _lastSize) < _lastSize * Hysteresis)
            return;

        _lastSize = size;
        _current = null;
        foreach (var (minSize, preset) in room.Elongation > CorridorElongation ? Corridors : Rooms)
        {
            if (size >= minSize)
                _current = preset;
        }
    }

    private IAuxiliaryAudio GetAuxiliary(ProtoId<AudioPresetPrototype> preset)
    {
        if (_auxiliaries.TryGetValue(preset, out var uid) && TryComp(uid, out AudioAuxiliaryComponent? existing))
            return existing.Auxiliary;

        var auxiliary = _audio.CreateAuxiliary();
        var effect = _audio.CreateEffect();
        _audio.SetEffectPreset(effect.Entity, effect.Component, _proto.Index(preset));
        _audio.SetEffect(auxiliary.Entity, auxiliary.Component, effect.Entity);
        _auxiliaries[preset] = auxiliary.Entity;
        return auxiliary.Component.Auxiliary;
    }
}
