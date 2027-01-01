using System.Numerics;
using Content.Shared.Sprite;
using Robust.Client.ComponentTrees;
using Robust.Client.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics;

namespace Content.Client.Sprite;

public sealed partial class SpriteFadeSystem
{
    [Dependency] private SpriteTreeSystem _tree = default!;

    private bool AnyFadeable(MapCoordinates point)
    {
        var state = (Query: _fadeQuery, Found: false);
        _tree.QueryAabb(ref state,
            static (ref (EntityQuery<SpriteFadeComponent> Query, bool Found) state, in ComponentTreeEntry<SpriteComponent> entry) =>
            {
                state.Found = state.Query.HasComponent(entry.Uid);
                return !state.Found;
            },
            point.MapId,
            Box2.CenteredAround(point.Position, Vector2.One));

        return state.Found;
    }
}
