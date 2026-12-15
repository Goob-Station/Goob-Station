using Content.Goobstation.Shared.ContinuousBeam;
using Robust.Client.Graphics;
using Robust.Shared.Player;

namespace Content.Goobstation.Client.ContinuousBeam;

public sealed partial class ContinuousBeamSystem : SharedContinuousBeamSystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    private readonly Dictionary<EntityUid, EntityUid> _loops = new();
    private readonly List<EntityUid> _toStop = new();

    public override void Initialize()
    {
        base.Initialize();

        _overlay.AddOverlay(new ContinuousBeamOverlay());
        SubscribeLocalEvent<ContinuousBeamComponent, ComponentShutdown>(OnShutdown);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<ContinuousBeamOverlay>();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var query = EntityQueryEnumerator<ContinuousBeamComponent>();
        while (query.MoveNext(out var uid, out var beam))
        {
            var playing = _loops.ContainsKey(uid);
            if (beam.Active && beam.LoopSound != null && !playing)
            {
                var stream = Audio.PlayEntity(beam.LoopSound, Filter.Local(), uid, false, beam.LoopSound.Params.WithLoop(true));
                if (stream != null)
                    _loops[uid] = stream.Value.Entity;
            }
            else if (!beam.Active && playing)
            {
                StopLoop(uid);
            }
        }

        _toStop.Clear();
        foreach (var uid in _loops.Keys)
        {
            if (TerminatingOrDeleted(uid))
                _toStop.Add(uid);
        }

        foreach (var uid in _toStop)
        {
            StopLoop(uid);
        }
    }

    private void OnShutdown(Entity<ContinuousBeamComponent> ent, ref ComponentShutdown args)
    {
        StopLoop(ent);
    }

    private void StopLoop(EntityUid uid)
    {
        if (!_loops.Remove(uid, out var stream))
            return;

        Audio.Stop(stream);
    }
}
