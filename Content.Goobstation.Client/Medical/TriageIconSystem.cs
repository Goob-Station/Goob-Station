using Content.Goobstation.Shared.Medical.Triage;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Medical;

public sealed partial class TriageIconSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly ProtoId<HealthIconPrototype> Green = "TriageIconGreen";
    private static readonly ProtoId<HealthIconPrototype> Yellow = "TriageIconYellow";
    private static readonly ProtoId<HealthIconPrototype> Red = "TriageIconRed";
    private static readonly ProtoId<HealthIconPrototype> Black = "TriageIconBlack";

    [SubscribeLocalEvent]
    private void OnGetIcons(Entity<TriagedComponent> ent, ref GetStatusIconsEvent args)
    {
        var id = ent.Comp.Level switch
        {
            TriageLevel.Yellow => Yellow,
            TriageLevel.Red => Red,
            TriageLevel.Black => Black,
            _ => Green,
        };

        if (_prototype.TryIndex(id, out var icon))
            args.StatusIcons.Add(icon);
    }
}
