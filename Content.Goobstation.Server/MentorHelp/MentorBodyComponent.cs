using Robust.Shared.Network;

namespace Content.Goobstation.Server.MentorHelp;

[RegisterComponent, Access(typeof(MentorHologramSystem))]
public sealed partial class MentorBodyComponent : Component
{
    [ViewVariables]
    public NetUserId Mentor;
}
