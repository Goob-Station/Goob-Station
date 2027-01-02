using Content.Goobstation.Common.Atmos;
using Content.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Atmos;

public sealed partial class BreachWindSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;

    private static readonly EntProtoId WindPrototype = "BreachWindSound";
    private static readonly SoundSpecifier BlastSound = new SoundCollectionSpecifier("BreachDecompression");
    private static readonly TimeSpan Linger = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan BlastCooldown = TimeSpan.FromSeconds(6);

    private const int PatchSize = 4;
    private const float MinPressure = 15f;
    private const float MaxPressure = 250f;
    private const float MinVolume = -12f;
    private const float MaxVolume = 2f;
    private const float VolumeStep = 1f;
    private const float BlastPressure = 40f;
    private const float BlastVolume = 4f;
    private const float BlastRange = 16f;
    private const float BlastSpacing = 10f;

    private readonly Dictionary<(EntityUid Grid, Vector2i Patch), Wind> _winds = new();
    private readonly List<(EntityUid Grid, Vector2i Patch)> _expired = new();
    private readonly List<(EntityUid Grid, Vector2i Tile, TimeSpan Time)> _blasts = new();

    [SubscribeLocalEvent]
    private void OnAirRush(Entity<MapGridComponent> ent, ref AirRushEvent args)
    {
        if (args.PressureDifference < MinPressure)
            return;

        var strength = Math.Clamp((args.PressureDifference - MinPressure) / (MaxPressure - MinPressure), 0f, 1f);
        var volume = MathHelper.Lerp(MinVolume, MaxVolume, strength);
        var key = (ent.Owner, new Vector2i(
            (int) MathF.Floor(args.Tile.X / (float) PatchSize),
            (int) MathF.Floor(args.Tile.Y / (float) PatchSize)));

        if (!_winds.TryGetValue(key, out var wind) || !Exists(wind.Entity))
        {
            wind = new Wind { Entity = Spawn(WindPrototype, _map.ToCenterCoordinates(ent, args.Tile, ent.Comp)) };
            _winds[key] = wind;
        }

        wind.Until = _timing.CurTime + Linger;
        wind.Loudest = MathF.Max(wind.Loudest, volume);

        if (wind.Blasted || args.PressureDifference < BlastPressure)
            return;

        wind.Blasted = true;
        PlayBlast(ent, args.Tile, volume);
    }

    private void PlayBlast(Entity<MapGridComponent> grid, Vector2i tile, float volume)
    {
        var now = _timing.CurTime;
        _blasts.RemoveAll(blast => now - blast.Time > BlastCooldown);
        foreach (var blast in _blasts)
        {
            if (blast.Grid == grid.Owner && (blast.Tile - tile).Length <= BlastSpacing)
                return;
        }

        _blasts.Add((grid, tile, now));
        var audioParams = AudioParams.Default
            .WithVolume(volume + BlastVolume)
            .WithMaxDistance(BlastRange)
            .WithVariation(0.08f);
        _audio.PlayPvs(BlastSound, _map.ToCenterCoordinates(grid, tile, grid.Comp), audioParams);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_winds.Count == 0)
            return;

        _expired.Clear();
        foreach (var (key, wind) in _winds)
        {
            if (_timing.CurTime >= wind.Until || !Exists(wind.Entity))
            {
                _expired.Add(key);
                continue;
            }

            if (wind.Loudest > float.MinValue && MathF.Abs(wind.Loudest - wind.Volume) >= VolumeStep)
            {
                wind.Volume = wind.Loudest;
                _ambient.SetVolume(wind.Entity, wind.Volume);
            }

            wind.Loudest = float.MinValue;
        }

        foreach (var key in _expired)
        {
            if (_winds.Remove(key, out var wind) && Exists(wind.Entity))
                QueueDel(wind.Entity);
        }
    }

    private sealed class Wind
    {
        public EntityUid Entity;
        public TimeSpan Until;
        public float Volume = float.MinValue;
        public float Loudest = float.MinValue;
        public bool Blasted;
    }
}
