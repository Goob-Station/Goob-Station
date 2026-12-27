using Content.Shared.Nutrition.Components;
using Content.Shared.Verbs;

namespace Content.Shared.Nutrition.EntitySystems;

public sealed partial class ShakeableSystem
{
    private const int QuickShakePriority = 4;

    [SubscribeLocalEvent]
    private void AddQuickShakeVerb(Entity<ShakeableComponent> entity, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (args.Hands == null
            || !args.CanAccess
            || !args.CanInteract
            || !IsQuickShake(entity, args.User)
            || !CanShake((entity, entity.Comp), args.User))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(entity.Comp.ShakeVerbText),
            Act = () => TryStartShake((entity, entity.Comp), user),
            Priority = QuickShakePriority,
        });
    }

    private bool IsQuickShake(EntityUid uid, EntityUid user)
    {
        return TryComp<OpenableComponent>(uid, out var openable)
            && !openable.Opened
            && !openable.Closeable
            && _hands.IsHolding(user, uid, out _);
    }
}
