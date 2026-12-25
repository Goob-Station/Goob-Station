using Content.Goobstation.Shared.Lavaland.MobPhases;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using System.Diagnostics.CodeAnalysis;

namespace Content.Goobstation.Client.Lavaland.MobPhases;

public sealed partial class MobPhaseSpriteSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IResourceCache _resource = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MobPhaseSpriteComponent, MobPhasesComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var comp, out var phases, out var sprite))
        {
            if (comp.AppliedPhase == phases.CurrentPhase && comp.AppliedTransitioning == phases.Transitioning) continue;

            comp.AppliedPhase = phases.CurrentPhase;
            comp.AppliedTransitioning = phases.Transitioning;

            if (!TryGetLayers(comp, phases, out var layers)) continue;

            ApplyLayers((uid, sprite), layers);
        }
    }

    private bool TryGetLayers(MobPhaseSpriteComponent comp, MobPhasesComponent phases, [NotNullWhen(true)] out List<MobPhaseSpriteLayer>? layers)
    {
        if (phases.Transitioning && comp.Transitions.TryGetValue(phases.CurrentPhase, out layers)) return true;

        return comp.Phases.TryGetValue(phases.CurrentPhase, out layers);
    }

    private void ApplyLayers(Entity<SpriteComponent?> ent, List<MobPhaseSpriteLayer> layers)
    {
        foreach (var data in layers)
        {
            if (data.Rsi is { } path && _resource.TryGetResource<RSIResource>(path, out var rsi))
            {
                if (data.State is { } rsiState)
                {
                    _sprite.LayerSetRsi(ent, data.Layer, rsi.RSI, rsiState);
                }
                else
                {
                    _sprite.LayerSetRsi(ent, data.Layer, rsi.RSI);
                }
            }
            else if (data.State is { } state)
            {
                _sprite.LayerSetRsiState(ent, data.Layer, state);
            }

            if (data.State is not null && data.RestartAnimation)
            {
                _sprite.LayerSetAnimationTime(ent, data.Layer, 0f);
            }

            if (data.Offset is { } offset)
            {
                _sprite.LayerSetOffset(ent, data.Layer, offset);
            }

            if (data.Scale is { } scale)
            {
                _sprite.LayerSetScale(ent, data.Layer, scale);
            }

            if (data.Color is { } color)
            {
                _sprite.LayerSetColor(ent, data.Layer, color);
            }

            if (data.Visible is { } visible)
            {
                _sprite.LayerSetVisible(ent, data.Layer, visible);
            }
        }
    }
}
