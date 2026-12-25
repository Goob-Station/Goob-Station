using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared._Shitmed.Medical.Surgery.Steps;

namespace Content.Goobstation.Shared.Contamination;

public sealed partial class SiteInfectionSurgerySystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnDebrideStep(Entity<SurgeryDebrideStepComponent> ent, ref SurgeryStepEvent args)
    {
        if (!TryComp<SiteInfectionComponent>(args.Part, out var infection))
            return;

        infection.Level = Math.Min(infection.Level, ent.Comp.Remaining);
        infection.Sanitization = 0f;
        infection.Stage = SiteInfectionStage.Colonized;
        Dirty(args.Part, infection);
    }

    [SubscribeLocalEvent]
    private void OnDebrideCheck(Entity<SurgeryDebrideStepComponent> ent, ref SurgeryStepCompleteCheckEvent args)
    {
        if (TryComp<SiteInfectionComponent>(args.Part, out var infection) && infection.Stage > SiteInfectionStage.Colonized)
            args.Cancelled = true;
    }
}
