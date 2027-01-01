using System.Numerics;
using Content.Client.Humanoid; // Goob
using Content.Shared.Humanoid; // Goob
using Content.Shared.Sprite;
using Robust.Client.GameObjects;

namespace Content.Client.Sprite;

public sealed class ScaleVisualsSystem : SharedScaleVisualsSystem
{
    [Dependency] private readonly SpriteSystem _sprite = default!;
    [Dependency] private readonly HumanoidAppearanceSystem _humanoid = default!; // Goob

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ScaleVisualsComponent, AppearanceChangeEvent>(OnChangeData);
    }

    private void OnChangeData(Entity<ScaleVisualsComponent> ent, ref AppearanceChangeEvent args)
    {
        if (!args.AppearanceData.TryGetValue(ScaleVisuals.Scale, out var scale) ||
            args.Sprite == null) return;

        // Goob edit start
        if (TryComp<HumanoidAppearanceComponent>(ent, out var humanoid))
        {
            _humanoid.UpdateScale((ent, humanoid, args.Sprite), (Vector2)scale);
            return;
        }
        // Goob edit end

        // save the original scale
        ent.Comp.OriginalScale ??= args.Sprite.Scale;

        var vecScale = (Vector2)scale;
        _sprite.SetScale((ent.Owner, args.Sprite), vecScale);
    }

    // revert to the original scale
    protected override void ResetScale(Entity<Shared.Sprite.ScaleVisualsComponent> ent)
    {
        base.ResetScale(ent);

        // Goob edit start
        if (TryComp<HumanoidAppearanceComponent>(ent, out var humanoid) && TryComp<SpriteComponent>(ent, out var sprite))
        {
            _humanoid.UpdateScale((ent, humanoid, sprite), Vector2.One);
            return;
        }
        // Goob edit end

        if (ent.Comp.OriginalScale != null)
            _sprite.SetScale(ent.Owner, ent.Comp.OriginalScale.Value);
    }
}
