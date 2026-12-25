using Content.Goobstation.Shared.Splatter;

namespace Content.Goobstation.Client.Splatter;

[RegisterComponent, Access(typeof(SplatterVisualsSystem))]
public sealed partial class SplatterVisualsComponent : Component
{
    [ViewVariables]
    public readonly List<SplatterDrop> Drops = new();

    [ViewVariables]
    public readonly List<TimeSpan> Landed = new();

    [ViewVariables]
    public TimeSpan AnimateUntil;

    [ViewVariables]
    public TimeSpan DryUntil;

    [ViewVariables]
    public TimeSpan RunUntil;

    [ViewVariables]
    public int Revision;
}
