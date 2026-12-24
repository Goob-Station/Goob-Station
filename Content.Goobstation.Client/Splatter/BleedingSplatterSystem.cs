using Content.Goobstation.Shared.Splatter;
using Robust.Shared.Player;

namespace Content.Goobstation.Client.Splatter;

public sealed partial class BleedingSplatterSystem : SharedBleedingSplatterSystem
{
    [Dependency] private ISharedPlayerManager _player = default!;

    protected override bool ShouldSimulate(EntityUid uid, EntityUid predictor)
    {
        return predictor == _player.LocalEntity;
    }
}
