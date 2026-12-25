using Content.Goobstation.Server.Stains;
using Content.Goobstation.Shared.Splatter;
using Content.Goobstation.Shared.Stains;
using Content.Shared.Chemistry.Components;

namespace Content.Goobstation.Server.Splatter;

public sealed partial class PressurizedSplatterSystem : SharedPressurizedSplatterSystem
{
    [Dependency] private StainSystem _stains = default!;
    [Dependency] private ThrownSplashSystem _thrownSplash = default!;

    private const float FaceStain = 2.5f;

    protected override void Soak(EntityUid container, EntityUid? target, Solution solution)
    {
        _thrownSplash.MarkSprayed(container);

        if (target is { } victim)
            _stains.StainMob(victim, solution, FaceStain, StainRegion.Head);
    }
}
