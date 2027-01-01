using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Medical.PatientCare;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Medical;

public sealed partial class VitalsMonitorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    private static readonly TimeSpan AlarmInterval = TimeSpan.FromSeconds(0.6);

    private const int MinRate = 20;
    private const int MaxRate = 220;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.RealTime;
        var query = EntityQueryEnumerator<VitalsMonitorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.Muted
                || now < comp.NextBeep
                || !TryComp<HeartRateComponent>(comp.Patient, out var heart)
                || _mobState.IsDead(comp.Patient.Value))
                continue;

            var stopped = heart.Rhythm == HeartRhythm.Stopped;
            comp.NextBeep = now + (stopped
                ? AlarmInterval
                : TimeSpan.FromSeconds(60.0 / Math.Clamp(heart.Rate, MinRate, MaxRate)));

            var source = _container.TryGetOuterContainer(uid, xform, out var container) ? container.Owner : uid;
            _audio.PlayEntity(stopped ? comp.AlarmSound : comp.BeatSound, Filter.Local(), source, false);
        }
    }
}
