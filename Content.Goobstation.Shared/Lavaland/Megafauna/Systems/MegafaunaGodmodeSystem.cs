using Content.Goobstation.Shared.Lavaland.Megafauna.Components;
using Content.Shared.Damage.Systems;
using Robust.Shared.Player;

namespace Content.Goobstation.Shared.Lavaland.Megafauna.Systems;

public sealed class MegafaunaGodmodeSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MegafaunaGodmodeComponent, BeforeDamageChangedEvent>(OnBeforeDamageChanged);
    }

    private void OnBeforeDamageChanged(Entity<MegafaunaGodmodeComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (!args.CanBeCancelled) return;

        if (args.Origin is null || !HasComp<ActorComponent>(args.Origin))
        {
            args.Cancelled = true;
        }
    }
}
