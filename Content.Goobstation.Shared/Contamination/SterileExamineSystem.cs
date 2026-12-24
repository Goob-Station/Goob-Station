using Content.Goobstation.Shared.Disposable;
using Content.Shared.Examine;
using Content.Shared.Storage.Components;
using Robust.Shared.Containers;

namespace Content.Goobstation.Shared.Contamination;

public sealed partial class SterileExamineSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnSterileExamined(Entity<SterileComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("sterile-examine"));
    }

    [SubscribeLocalEvent]
    private void OnDisposableExamined(Entity<DisposableComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Used)
            args.PushMarkup(Loc.GetString("disposable-examine-used"));
    }

    [SubscribeLocalEvent]
    private void OnDisposableInsertAttempt(Entity<DisposableComponent> ent, ref ContainerGettingInsertedAttemptEvent args)
    {
        if (ent.Comp.Used && TryComp<BinComponent>(args.Container.Owner, out var bin) && args.Container.ID == bin.ContainerId)
            args.Cancel();
    }
}
