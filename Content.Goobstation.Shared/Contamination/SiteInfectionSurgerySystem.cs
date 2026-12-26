using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared._Shitmed.Medical.Surgery.Conditions;
using Content.Shared._Shitmed.Medical.Surgery.Steps;
using Content.Shared._Shitmed.Medical.Surgery.Steps.Parts;

namespace Content.Goobstation.Shared.Contamination;

public sealed partial class SiteInfectionSurgerySystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnNecroticValid(Entity<SurgeryNecroticConditionComponent> ent, ref SurgeryValidEvent args)
    {
        if (!IsNecrotic(args.Part) && !HasComp<DebridedTissueComponent>(args.Part))
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnIncisionClosed(Entity<IncisionOpenComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            RemComp<DebridedTissueComponent>(ent);
    }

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
        if (IsNecrotic(args.Part))
            args.Cancelled = true;
    }

    private bool IsNecrotic(EntityUid part)
    {
        return TryComp<SiteInfectionComponent>(part, out var infection) && infection.Stage == SiteInfectionStage.Necrotic;
    }
}
