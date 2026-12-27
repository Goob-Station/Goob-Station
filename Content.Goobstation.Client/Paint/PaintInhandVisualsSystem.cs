using Content.Client.Items.Systems;
using Content.Goobstation.Shared.Paint;
using Content.Shared.Hands;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Paint;

public sealed partial class PaintInhandVisualsSystem : EntitySystem
{
    private static readonly ProtoId<ShaderPrototype> InhandShader = "PaintInhand";
    private const string SurfaceParameter = "paintSurface";
    private const string DisplacedParameter = "displaced";

    [Dependency] private ItemSystem _item = default!;
    [Dependency] private PaintSurfaceSystem _paint = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    [SubscribeLocalEvent]
    private void OnTextureChanged(Entity<PaintInhandVisualsComponent> ent, ref PaintTextureChangedEvent args)
    {
        _item.VisualsChanged(ent);
    }

    [SubscribeLocalEvent]
    private void OnHeldVisualsUpdated(Entity<PaintInhandVisualsComponent> ent, ref HeldVisualsUpdatedEvent args)
    {
        if (!TryComp<SpriteComponent>(args.User, out var sprite))
            return;

        Entity<SpriteComponent?> user = (args.User, sprite);
        var texture = _paint.GetTexture(ent);
        foreach (var key in ent.Comp.Layers)
        {
            if (!args.RevealedLayers.Contains(key) || !_sprite.LayerMapTryGet(user, key, out var layer, false))
                continue;

            _sprite.LayerSetVisible(user, layer, texture != null);
            if (texture == null)
                continue;

            var shader = _proto.Index(InhandShader).InstanceUnique();
            shader.SetParameter(SurfaceParameter, texture);
            shader.SetParameter(DisplacedParameter, args.RevealedLayers.Contains($"{key}-displacement") ? 1f : 0f);
            sprite.LayerSetShader(layer, shader, InhandShader);
        }
    }
}
