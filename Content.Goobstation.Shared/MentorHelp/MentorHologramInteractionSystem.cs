using Content.Shared.Chat;
using Content.Shared.Interaction.Events;
using Content.Shared.Pointing;
using Content.Shared.Storage.Components;
using Robust.Shared.Containers;

namespace Content.Goobstation.Shared.MentorHelp;

public sealed partial class MentorHologramInteractionSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnInteractionAttempt(Entity<MentorHologramComponent> ent, ref InteractionAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnPointAttempt(Entity<MentorHologramComponent> ent, ref PointAttemptEvent args)
    {
        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnBeforeEmote(Entity<MentorHologramComponent> ent, ref BeforeEmoteEvent args)
    {
        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnStorageInsertAttempt(Entity<MentorHologramComponent> ent, ref InsertIntoEntityStorageAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnContainerInsertAttempt(Entity<MentorHologramComponent> ent, ref ContainerGettingInsertedAttemptEvent args)
    {
        args.Cancel();
    }
}
