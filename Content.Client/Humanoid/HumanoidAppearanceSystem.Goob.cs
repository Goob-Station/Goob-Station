using System.Numerics;
using Content.Shared.Humanoid;
using Content.Shared.Sprite;
using Robust.Client.GameObjects;

namespace Content.Client.Humanoid;

public sealed partial class HumanoidAppearanceSystem
{
    [Dependency] private readonly SharedScaleVisualsSystem _scaleVisuals = default!;

    public void UpdateScale(Entity<HumanoidAppearanceComponent, SpriteComponent> ent)
    {
        var scale = HasComp<ScaleVisualsComponent>(ent)
            ? _scaleVisuals.GetSpriteScale(ent)
            : Vector2.One;

        UpdateScale(ent, scale);
    }

    public void UpdateScale(Entity<HumanoidAppearanceComponent, SpriteComponent> ent, Vector2 scale)
    {
        var species = _prototypeManager.Index(ent.Comp1.Species);
        var size = GetValidSize(species, new Vector2(ent.Comp1.Width, ent.Comp1.Height));
        _sprite.SetScale((ent.Owner, ent.Comp2), size * scale);
    }
}
