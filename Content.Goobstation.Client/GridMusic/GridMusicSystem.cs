using Content.Goobstation.Shared.GridMusic;
using Content.Shared.GameTicking;
using Robust.Client.Audio;
using Robust.Client.Player;
using Robust.Shared.Audio.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.GridMusic;

/// <summary>
/// Handles the whole part of playing the actual music on the grid.
/// </summary>

public sealed partial class GridMusicSystem : SharedGridMusicSystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const float MinVolume = -32f;

    // keep while fading out so it can be faded back in.
    private readonly Dictionary<EntityUid, EntityUid> _streams = new();

    private readonly Dictionary<EntityUid, Fade> _fades = new();

    // where the song was when grid was left
    private readonly Dictionary<EntityUid, (float Position, TimeSpan Expires)> _saved = new();

    private readonly record struct Fade(EntityUid Grid, TimeSpan Start, TimeSpan Duration, float From, float To, bool StopAtEnd);

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_fades.Count == 0) return;

        var finished = new List<EntityUid>();
        foreach (var (stream, fade) in _fades)
        {
            if (!TryComp(stream, out AudioComponent? audio))
            {
                finished.Add(stream);
                _streams.Remove(fade.Grid);
                continue;
            }

            var progress = (float) ((_timing.CurTime - fade.Start) / fade.Duration);
            if (progress >= 1f)
            {
                _audio.SetVolume(stream, fade.To, audio);
                finished.Add(stream);

                if (fade.StopAtEnd)
                {
                    _audio.Stop(stream);
                    _streams.Remove(fade.Grid);
                }

                continue;
            }

            _audio.SetVolume(stream, MathHelper.Lerp(fade.From, fade.To, progress), audio);
        }

        foreach (var stream in finished)
        {
            _fades.Remove(stream);
        }
    }

    protected override void OnGridChanged(Entity<ActorComponent> ent, EntityUid? oldGrid, EntityUid? newGrid)
    {
        if (ent.Comp.PlayerSession != _player.LocalSession) return;

        if (oldGrid is not null)
        {
            LeaveGrid(oldGrid.Value);
        }

        if (newGrid is not null)
        {
            EnterGrid(newGrid.Value);
        }
    }

    [SubscribeLocalEvent]
    private void OnPlayerAttached(LocalPlayerAttachedEvent args)
    {
        var grid = Transform(args.Entity).GridUid;
        if (grid is null) return;

        EnterGrid(grid.Value);
    }

    [SubscribeLocalEvent]
    private void OnPlayerDetached(LocalPlayerDetachedEvent args)
    {
        var grid = Transform(args.Entity).GridUid;
        if (grid is null) return;

        LeaveGrid(grid.Value);
    }

    [SubscribeLocalEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        foreach (var stream in _streams.Values)
        {
            _audio.Stop(stream);
        }

        _streams.Clear();
        _fades.Clear();
        _saved.Clear();
    }

    private void EnterGrid(EntityUid grid)
    {
        if (!TryComp(grid, out GridMusicComponent? music)) return;

        var targetVolume = music.Sound.Params.Volume;

        // If its still fading out, just turn it around.
        if (_streams.TryGetValue(grid, out var existing) && TryComp(existing, out AudioComponent? existingAudio))
        {
            StartFade(grid, existing, existingAudio.Volume, targetVolume, music.FadeInTime, false);
            return;
        }

        var position = 0f;
        if (_saved.Remove(grid, out var saved) && saved.Expires > _timing.CurTime)
        {
            position = saved.Position;
        }

        var audioParams = music.Sound.Params.WithVolume(MinVolume).WithPlayOffset(position);
        var stream = _audio.PlayGlobal(music.Sound, Filter.Local(), false, audioParams);
        if (stream is null) return;

        _streams[grid] = stream.Value.Entity;
        StartFade(grid, stream.Value.Entity, MinVolume, targetVolume, music.FadeInTime, false);
    }

    private void LeaveGrid(EntityUid grid)
    {
        if (!_streams.TryGetValue(grid, out var stream) || !TryComp(stream, out AudioComponent? audio) || !TryComp(grid, out GridMusicComponent? music)) return;
        if (_fades.TryGetValue(stream, out var fade) && fade.StopAtEnd) return;

        _saved[grid] = (audio.PlaybackPosition, _timing.CurTime + music.ResumeTime);
        StartFade(grid, stream, audio.Volume, MinVolume, music.FadeOutTime, true);
    }

    private void StartFade(EntityUid grid, EntityUid stream, float from, float to, float duration, bool stopAtEnd)
    {
        if (duration <= 0f)
        {
            _fades.Remove(stream);
            _audio.SetVolume(stream, to);

            if (stopAtEnd)
            {
                _audio.Stop(stream);
                _streams.Remove(grid);
            }

            return;
        }

        _fades[stream] = new Fade(grid, _timing.CurTime, TimeSpan.FromSeconds(duration), from, to, stopAtEnd);
    }
}
