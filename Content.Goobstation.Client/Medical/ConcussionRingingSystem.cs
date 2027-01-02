using Content.Goobstation.Client.Audio;
using Content.Goobstation.Shared.Medical.Injuries;
using Robust.Client.Player;

namespace Content.Goobstation.Client.Medical;

public sealed partial class ConcussionRingingSystem : EntitySystem
{
    [Dependency] private ConcussionVisualsSystem _visuals = default!;
    [Dependency] private EarRingingSystem _ringing = default!;
    [Dependency] private IPlayerManager _player = default!;

    private const float StrengthPerLevel = 0.25f;
    private const float MinRise = 0.5f;

    [SubscribeLocalEvent]
    private void OnState(Entity<ConcussedComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        var rise = ent.Comp.Level - ent.Comp.LastRing;
        ent.Comp.LastRing = ent.Comp.Level;

        if (rise < MinRise || _player.LocalEntity != ent.Owner)
            return;

        _ringing.Ring(ent, ent.Comp.Level * StrengthPerLevel);
        _visuals.Hit();
    }
}
