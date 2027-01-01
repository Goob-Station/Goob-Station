using System.Linq;
using Content.Goobstation.Shared.Changeling.Components;
using Content.Goobstation.Shared.Contamination;
using Content.Goobstation.Shared.Devil;
using Content.Goobstation.Shared.Disease.Components;
using Content.Goobstation.Shared.Nightmare.Components;
using Content.Goobstation.Shared.Shadowling.Components;
using Content.Goobstation.Shared.Slasher.Components;
using Content.Shared._Goobstation.Wizard;
using Content.Shared._Shitcode.Heretic.Systems;
using Content.Shared._Shitmed.Antags.Abductor;
using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared._White.Xenomorphs.Xenomorph;
using Content.Shared.Damage.Components;
using Content.Shared.Ninja.Components;
using Content.Shared.Rejuvenate;
using Content.Shared.Zombies;

namespace Content.Goobstation.Server.Contamination;

public sealed partial class SiteInfectionSystem
{
    [Dependency] private SharedHereticSystem _heretic = default!;

    public bool IsImmune(EntityUid body)
    {
        return TryComp<SurgeryTargetComponent>(body, out var target) && target.SepsisImmune
            || HasComp<SiteInfectionImmuneComponent>(body)
            || HasComp<ChangelingIdentityComponent>(body)
            || HasComp<ZombieComponent>(body)
            || HasComp<ShadowlingComponent>(body)
            || HasComp<DevilComponent>(body)
            || HasComp<SlasherComponent>(body)
            || HasComp<NightmareComponent>(body)
            || HasComp<SpaceNinjaComponent>(body)
            || HasComp<AbductorComponent>(body)
            || HasComp<WizardComponent>(body)
            || HasComp<XenomorphComponent>(body)
            || HasComp<GodmodeComponent>(body)
            || _heretic.IsHereticOrGhoul(body);
    }

    private void ClearInfections(EntityUid body)
    {
        foreach (var (part, _) in _body.GetBodyChildren(body).ToArray())
        {
            RemComp<SiteInfectionComponent>(part);
        }
    }

    private void CureSepsis(EntityUid body)
    {
        if (!TryComp<DiseaseCarrierComponent>(body, out var carrier))
            return;

        foreach (var disease in carrier.Diseases.ContainedEntities.ToArray())
        {
            if (Prototype(disease)?.ID == Sepsis.Id)
                _disease.TryCure((body, carrier), disease);
        }
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<SurgeryTargetComponent> ent, ref RejuvenateEvent args)
    {
        ClearInfections(ent);
    }
}
