using Content.Goobstation.Shared.RemoteControl;
using Content.Server.Mind;

namespace Content.Goobstation.Server.RemoteControl;

/// <summary>
/// Ends remote control before the mind system reacts to the user's body being deleted.
/// Otherwise the mind would be permanently transferred into the controlled entity.
/// </summary>
public sealed partial class RemoteControlBodySystem : EntitySystem
{
    [Dependency] private RemoteControlSystem _remoteControl = default!;

    [SubscribeLocalEvent(before: [typeof(MindSystem)])]
    private void OnUserTerminating(Entity<RemoteControlUserComponent> ent, ref EntityTerminatingEvent args)
    {
        if (ent.Comp.Controlled is null) return;

        _remoteControl.TryStopControl(ent.Comp.Controlled.Value);
    }
}
