using Content.Shared.Examine;

namespace Content.Goobstation.Shared.Stains;

public sealed partial class StainExamineSystem : EntitySystem
{
    private const float LightThreshold = 0.05f;
    private const float HeavyThreshold = 0.5f;

    [SubscribeLocalEvent]
    private void OnExamined(Entity<StainableComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Intensity < LightThreshold)
            return;

        var key = ent.Comp.Intensity >= HeavyThreshold ? "stain-examine-heavy" : "stain-examine-light";
        args.PushMarkup(Loc.GetString(key, ("color", ent.Comp.Color.ToHex()), ("target", ent.Owner)));
    }
}
