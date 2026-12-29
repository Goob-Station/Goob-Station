using Content.Shared.Emag.Systems;
using Robust.Shared.Audio.Systems;

namespace Content.Goobstation.Shared.Silicon.Bots;

public abstract partial class SharedHygienebotSystem : EntitySystem
{
    [Dependency] protected SharedAudioSystem Audio = default!;
    [Dependency] protected EmagSystem Emag = default!;

    [SubscribeLocalEvent]
    private void OnEmagged(Entity<HygienebotComponent> ent, ref GotEmaggedEvent args)
    {
        if (!Emag.CompareFlag(args.Type, EmagType.Interaction) || Emag.CheckFlag(ent, EmagType.Interaction))
            return;

        Audio.PlayPredicted(ent.Comp.EmagSparkSound, ent, args.UserUid);
        args.Handled = true;
    }
}
