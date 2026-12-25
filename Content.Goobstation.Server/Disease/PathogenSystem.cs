using System.Linq;
using Content.Goobstation.Server.Contamination;
using Content.Goobstation.Shared.Disease;
using Content.Goobstation.Shared.Disease.Components;
using Content.Goobstation.Shared.Disease.Systems;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Disease;

public sealed partial class PathogenSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ContaminationSystem _contamination = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedDiseaseSystem _disease = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    public static readonly ProtoId<DiseaseSpreadPrototype> BloodSpread = "Blood";
    public static readonly ProtoId<DiseaseSpreadPrototype> ContactSpread = "Contact";

    private const float TransfusionChance = 0.5f;
    private const float TransfusionUnitsForFullPower = 5f;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(5);
    private static readonly string[] ShedSlots = { "outerClothing", "jumpsuit" };

    private readonly Dictionary<int, EntityUid> _templates = new();
    private readonly HashSet<int> _genotypes = new();
    private readonly Dictionary<int, float> _foreign = new();
    private readonly List<(ReagentId Id, FixedPoint2 Quantity)> _retag = new();

    private TimeSpan _nextUpdate;

    [SubscribeLocalEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _templates.Clear();
    }

    public void Register(Entity<DiseaseComponent> disease)
    {
        if (_templates.TryGetValue(disease.Comp.Genotype, out var existing) && !TerminatingOrDeleted(existing))
            return;

        if (_disease.TryClone((disease, disease.Comp)) is { } template)
            _templates[disease.Comp.Genotype] = template;
    }

    public bool TryGetTemplate(int genotype, out EntityUid template)
    {
        return _templates.TryGetValue(genotype, out template) && !TerminatingOrDeleted(template);
    }

    public bool TryInfect(EntityUid target, int genotype, float power, float chance, ProtoId<DiseaseSpreadPrototype> spreadType)
    {
        if (!_templates.TryGetValue(genotype, out var template) || TerminatingOrDeleted(template))
            return false;

        if (!TryComp<DiseaseCarrierComponent>(target, out var carrier) || !_disease.CanInfect((target, carrier, null), genotype))
            return false;

        return _disease.DoInfectionAttempt(target, template, power, chance, spreadType);
    }

    public void CollectGenotypes(Entity<DiseaseCarrierComponent> carrier, HashSet<int> genotypes)
    {
        foreach (var uid in carrier.Comp.Diseases.ContainedEntities)
        {
            if (!TryComp<DiseaseComponent>(uid, out var disease))
                continue;

            Register((uid, disease));
            genotypes.Add(disease.Genotype);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;

        var query = EntityQueryEnumerator<DiseaseCarrierComponent, BloodstreamComponent>();
        while (query.MoveNext(out var uid, out var carrier, out var bloodstream))
        {
            _genotypes.Clear();
            CollectGenotypes((uid, carrier), _genotypes);

            if (!_solutions.ResolveSolution(uid, bloodstream.BloodSolutionName, ref bloodstream.BloodSolution, out var blood))
                continue;

            if (!SameGenotypes(bloodstream.BloodReferenceSolution, _genotypes))
                Retag((uid, bloodstream), bloodstream.BloodSolution.Value, blood);

            ScanForeign(uid, blood);
        }
    }

    private void ScanForeign(EntityUid uid, Solution blood)
    {
        _foreign.Clear();
        foreach (var (reagent, quantity) in blood.Contents)
        {
            if (reagent.Data is not { } data)
                continue;

            foreach (var entry in data)
            {
                if (entry is not PathogenData pathogen)
                    continue;

                foreach (var genotype in pathogen.Genotypes)
                {
                    if (!_genotypes.Contains(genotype))
                        _foreign[genotype] = _foreign.GetValueOrDefault(genotype) + quantity.Float();
                }
            }
        }

        foreach (var (genotype, units) in _foreign)
        {
            TryInfect(uid, genotype, Math.Min(1f, units / TransfusionUnitsForFullPower), TransfusionChance, BloodSpread);
        }
    }

    private static bool SameGenotypes(Solution reference, HashSet<int> genotypes)
    {
        foreach (var (reagent, _) in reference.Contents)
        {
            var pathogen = reagent.Data?.OfType<PathogenData>().FirstOrDefault();
            if (pathogen == null)
                return genotypes.Count == 0;

            return pathogen.Genotypes.SetEquals(genotypes);
        }

        return true;
    }

    private void Retag(Entity<BloodstreamComponent> ent, Entity<SolutionComponent> solution, Solution blood)
    {
        var data = new List<ReagentData>(_bloodstream.GetEntityBloodData((ent.Owner, ent.Comp)));
        data.RemoveAll(x => x is PathogenData);
        if (_genotypes.Count > 0)
            data.Add(new PathogenData { Genotypes = new HashSet<int>(_genotypes) });

        _bloodstream.SetBloodReagentData(ent, data);

        _retag.Clear();
        foreach (var (reagent, quantity) in blood.Contents)
        {
            if (_bloodstream.IsBloodReagent(ent, reagent.Prototype))
                _retag.Add((reagent, quantity));
        }

        if (_retag.Count == 0)
            return;

        foreach (var (reagent, quantity) in _retag)
        {
            blood.RemoveReagent(new ReagentQuantity(reagent, quantity));

            var newData = reagent.Data == null ? new List<ReagentData>() : reagent.Data.Where(x => x is not PathogenData).Select(x => x.Clone()).ToList();
            if (_genotypes.Count > 0)
                newData.Add(new PathogenData { Genotypes = new HashSet<int>(_genotypes) });

            blood.AddReagent(new ReagentId(reagent.Prototype, newData), quantity);
        }

        _solutions.UpdateChemicals(solution, false);
    }

    [SubscribeLocalEvent]
    private void OnShedEffect(Entity<DiseaseShedEffectComponent> ent, ref DiseaseEffectEvent args)
    {
        Register(args.Disease);

        var carrier = args.Ent.Owner;
        var genotype = args.Disease.Comp.Genotype;
        var scale = (ent.Comp.SeverityScale ? args.Comp.Severity : 1f) * (ent.Comp.ProgressScale ? args.Disease.Comp.InfectionProgress : 1f);

        _contamination.AddHandStrain(carrier, genotype, ent.Comp.HandLoad * scale);
        foreach (var slot in ShedSlots)
        {
            if (_inventory.TryGetSlotEntity(carrier, slot, out var worn))
                _contamination.AddStrain(worn.Value, genotype, ent.Comp.WornLoad * scale);
        }
    }
}
