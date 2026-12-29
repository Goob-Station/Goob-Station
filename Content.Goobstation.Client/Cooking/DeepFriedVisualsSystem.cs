using Content.Goobstation.Shared.Cooking.Components;
using Robust.Client.GameObjects;

namespace Content.Goobstation.Client.Cooking;

public sealed partial class DeepFriedVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<DeepFriedComponent> ent, ref ComponentStartup args)
    {
        UpdateColor(ent);
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<DeepFriedComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateColor(ent);
    }

    private void UpdateColor(Entity<DeepFriedComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite) || ent.Comp.StageColors.Count == 0)
            return;

        var index = Math.Clamp(ent.Comp.Stage, 0, ent.Comp.StageColors.Count - 1);
        _sprite.SetColor((ent, sprite), ent.Comp.StageColors[index]);
    }
}
