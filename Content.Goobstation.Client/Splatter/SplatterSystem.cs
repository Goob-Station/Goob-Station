using Content.Goobstation.Shared.Splatter;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Splatter;

public sealed partial class SplatterSystem : SharedSplatterSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private SplatterSpraySystem _spray = default!;
    [Dependency] private SplatterPredictionSystem _prediction = default!;

    protected override void Dispatch(
        SplatterSpray spray,
        SplatterSprayEvent ev,
        SplatterColor color,
        List<SplatterLanding> landings)
    {
        if (spray.Predictor is not { } predictor || predictor != _player.LocalEntity)
            return;

        _spray.Play(ev);

        var now = _timing.CurTime;
        foreach (var landing in landings)
        {
            _prediction.Add(landing.Grid,
                landing.Tile,
                landing.Face,
                landing.Drop,
                color,
                now + TimeSpan.FromSeconds(landing.Time));
        }
    }
}
