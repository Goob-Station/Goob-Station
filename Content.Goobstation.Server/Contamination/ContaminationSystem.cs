using System.Linq;
using Content.Goobstation.Server.Disease;
using Content.Goobstation.Shared.Contamination;
using Content.Goobstation.Shared.Disease;
using Content.Goobstation.Shared.Disease.Components;
using Content.Goobstation.Shared.Disposable;
using Content.Goobstation.Shared.Stains;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Examine;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Contamination;

public sealed partial class ContaminationSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private PathogenSystem _pathogen = default!;

    public const float MaxGerms = 100f;
    public const float NonSterileBaseline = 10f;
    public const float BareHandBaseline = 25f;
    public const float SterileLossThreshold = 2f;

    private const float ContactShare = 0.15f;
    private const float StainBloodTarget = 120f;
    private const float StainResidueTarget = 30f;
    private const float GrowthPerSecond = 0.1f;
    private const float DecayPerSecond = 0.05f;
    private const float WornLeakPerSecond = 0.003f;
    private const float WashEfficiency = 0.8f;
    private const float PrepSanitizationPerUnit = 2f;
    private const float SterilizeUnits = 1f;

    private const float StrainDecayPerTick = 0.97f;
    private const float StrainMin = 0.02f;
    private const float StainStrainScale = 2f;
    private const float ContactInfectChance = 0.15f;
    private const float WornInfectChance = 0.02f;
    private const float HandFaceInfectChance = 0.03f;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PrepDuration = TimeSpan.FromMinutes(5);

    private static readonly string[] BodyClothingSlots = { "outerClothing", "jumpsuit" };

    private static readonly Dictionary<ProtoId<ReagentPrototype>, float> Disinfectants = new()
    {
        { "Sterilizine", 0.5f },
        { "Bleach", 0.3f },
        { "SpaceCleaner", 0.2f },
        { "Ethanol", 0.15f },
    };

    private static readonly ProtoId<ReagentPrototype> SterilizingReagent = "Sterilizine";

    private TimeSpan _nextUpdate;
    private EntityQuery<ContaminationComponent> _query;
    private EntityQuery<SterileComponent> _sterileQuery;
    private EntityQuery<HandsComponent> _handsQuery;

    public override void Initialize()
    {
        base.Initialize();

        _query = GetEntityQuery<ContaminationComponent>();
        _sterileQuery = GetEntityQuery<SterileComponent>();
        _handsQuery = GetEntityQuery<HandsComponent>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;
        var dt = (float) UpdateInterval.TotalSeconds;

        var stains = EntityQueryEnumerator<StainableComponent>();
        while (stains.MoveNext(out var uid, out var stain))
        {
            var target = StainTarget(stain);
            if (target <= 0f && !_query.HasComp(uid))
                continue;

            var comp = EnsureComp<ContaminationComponent>(uid);
            comp.Germs = Approach(comp.Germs, target, dt);
            DecayStrains(comp);
            StainStrains(uid, comp, stain);
            if (comp.Germs > SterileLossThreshold)
                MarkNonSterile(uid);
            else if (IsClean(comp))
                RemCompDeferred<ContaminationComponent>(uid);
        }

        var rotting = EntityQueryEnumerator<RottingComponent>();
        while (rotting.MoveNext(out var uid, out _))
        {
            var comp = EnsureComp<ContaminationComponent>(uid);
            comp.Germs = Approach(comp.Germs, MaxGerms, dt);
            comp.HandGerms = Approach(comp.HandGerms, MaxGerms, dt);
        }

        var mobs = EntityQueryEnumerator<MobStateComponent, InventoryComponent>();
        while (mobs.MoveNext(out var uid, out _, out _))
        {
            UpdateWorn(uid, dt);
        }

        var germs = EntityQueryEnumerator<ContaminationComponent>();
        while (germs.MoveNext(out var uid, out var comp))
        {
            if (HasComp<StainableComponent>(uid) || HasComp<RottingComponent>(uid))
                continue;

            comp.Germs = Math.Max(0f, comp.Germs - DecayPerSecond * dt);
            comp.HandGerms = Math.Max(0f, comp.HandGerms - DecayPerSecond * dt);
            DecayStrains(comp);
            if (IsClean(comp))
                RemCompDeferred<ContaminationComponent>(uid);
        }
    }

    private static bool IsClean(ContaminationComponent comp)
    {
        return comp.Germs <= 0.01f && comp.HandGerms <= 0.01f && comp.Strains.Count == 0 && comp.HandStrains.Count == 0;
    }

    private static void DecayStrains(ContaminationComponent comp)
    {
        ScaleStrains(comp.Strains, StrainDecayPerTick);
        ScaleStrains(comp.HandStrains, StrainDecayPerTick);
    }

    private static void ScaleStrains(Dictionary<int, float> strains, float factor)
    {
        if (strains.Count == 0)
            return;

        foreach (var genotype in strains.Keys.ToArray())
        {
            var load = strains[genotype] * factor;
            if (load < StrainMin)
                strains.Remove(genotype);
            else
                strains[genotype] = load;
        }
    }

    private void StainStrains(EntityUid uid, ContaminationComponent comp, StainableComponent stain)
    {
        var max = stain.MaxVolume.Float();
        if (max <= 0f)
            return;

        foreach (var (reagent, quantity) in stain.Reagents.Contents)
        {
            if (reagent.Data is not { } data)
                continue;

            foreach (var entry in data)
            {
                if (entry is not PathogenData pathogen)
                    continue;

                var load = Math.Min(1f, quantity.Float() / max * StainStrainScale);
                foreach (var genotype in pathogen.Genotypes)
                {
                    AddStrain(uid, genotype, load);
                }
            }
        }
    }

    private void UpdateWorn(EntityUid mob, float dt)
    {
        var worn = 0f;
        foreach (var slot in BodyClothingSlots)
        {
            if (!_inventory.TryGetSlotEntity(mob, slot, out var item) || !_query.TryComp(item, out var clothing))
                continue;

            worn = Math.Max(worn, clothing.Germs);
            TryInfectFrom(mob, clothing.Strains, WornInfectChance);
        }

        if (GetGloves(mob) == null && _query.TryComp(mob, out var self))
            TryInfectFrom(mob, self.HandStrains, HandFaceInfectChance);

        if (worn > 0f)
        {
            var comp = EnsureComp<ContaminationComponent>(mob);
            if (worn > comp.Germs)
                comp.Germs += (worn - comp.Germs) * Math.Min(1f, WornLeakPerSecond * dt);
        }

        if (_inventory.TryGetSlotEntity(mob, "mask", out var mask)
            && TryComp<DisposableComponent>(mask, out var disposable)
            && disposable.WearLimit is { } limit
            && !disposable.Used)
        {
            disposable.WornTime += UpdateInterval;
            if (disposable.WornTime >= limit)
                MarkNonSterile(mask.Value);
        }
    }

    private static float StainTarget(StainableComponent stain)
    {
        return Math.Clamp(stain.Blood * StainBloodTarget + stain.Residue * StainResidueTarget, 0f, MaxGerms);
    }

    private static float Approach(float current, float target, float dt)
    {
        if (current < target)
            return Math.Min(target, current + GrowthPerSecond * dt);

        return Math.Max(target, current - DecayPerSecond * dt);
    }

    public bool IsSterile(EntityUid uid)
    {
        return _sterileQuery.HasComp(uid);
    }

    public float GetGerms(EntityUid uid)
    {
        if (_sterileQuery.HasComp(uid))
            return 0f;

        var germs = _query.TryComp(uid, out var comp) ? comp.Germs : 0f;
        return Math.Max(germs, NonSterileBaseline);
    }

    public float GetSkinGerms(EntityUid mob)
    {
        return _query.TryComp(mob, out var comp) ? comp.Germs : 0f;
    }

    public EntityUid? GetGloves(EntityUid mob)
    {
        return _inventory.TryGetSlotEntity(mob, "gloves", out var gloves) ? gloves : null;
    }

    public float GetHandGerms(EntityUid mob)
    {
        if (GetGloves(mob) is { } gloves)
            return GetGerms(gloves);

        var germs = _query.TryComp(mob, out var comp) ? comp.HandGerms : 0f;
        return Math.Max(germs, BareHandBaseline);
    }

    public void Contaminate(EntityUid uid, float amount, EntityUid? source = null)
    {
        if (amount <= 0f)
            return;

        if (amount > SterileLossThreshold)
            MarkNonSterile(uid);

        if (_sterileQuery.HasComp(uid))
            return;

        var comp = EnsureComp<ContaminationComponent>(uid);
        comp.Germs = Math.Min(MaxGerms, comp.Germs + amount);
        if (source != comp.Patient)
            comp.Patient = null;
    }

    public void ContaminateHands(EntityUid mob, float amount, EntityUid? source = null)
    {
        if (amount <= 0f)
            return;

        if (GetGloves(mob) is { } gloves)
        {
            Contaminate(gloves, amount, source);
            return;
        }

        if (amount > SterileLossThreshold)
            RemComp<WashedHandsComponent>(mob);

        var comp = EnsureComp<ContaminationComponent>(mob);
        comp.HandGerms = Math.Min(MaxGerms, comp.HandGerms + amount);
        if (source != comp.Patient)
            comp.Patient = null;
    }

    public float GetSurgeryGerms(EntityUid surface, EntityUid patient)
    {
        if (_query.TryComp(surface, out var comp) && comp.Patient == patient)
            return comp.PatientWasSterile ? 0f : Math.Max(comp.PrePatientGerms, NonSterileBaseline);

        return GetGerms(surface);
    }

    public float GetSurgeryHandGerms(EntityUid mob, EntityUid patient)
    {
        if (GetGloves(mob) is { } gloves)
            return GetSurgeryGerms(gloves, patient);

        if (_query.TryComp(mob, out var comp) && comp.Patient == patient)
            return Math.Max(comp.PrePatientGerms, BareHandBaseline);

        return GetHandGerms(mob);
    }

    public void PickUpFromPatient(EntityUid surface, EntityUid patient, float amount)
    {
        if (IsPermanentlySterile(surface))
            return;

        var comp = EnsureComp<ContaminationComponent>(surface);
        if (comp.Patient != patient)
        {
            comp.Patient = patient;
            comp.PatientWasSterile = _sterileQuery.HasComp(surface);
            comp.PrePatientGerms = comp.Germs;
        }

        MarkNonSterile(surface);
        comp.Germs = Math.Min(MaxGerms, comp.Germs + amount);
    }

    public void PickUpHandsFromPatient(EntityUid mob, EntityUid patient, float amount)
    {
        if (GetGloves(mob) is { } gloves)
        {
            PickUpFromPatient(gloves, patient, amount);
            return;
        }

        RemComp<WashedHandsComponent>(mob);
        var comp = EnsureComp<ContaminationComponent>(mob);
        if (comp.Patient != patient)
        {
            comp.Patient = patient;
            comp.PatientWasSterile = false;
            comp.PrePatientGerms = comp.HandGerms;
        }

        comp.HandGerms = Math.Min(MaxGerms, comp.HandGerms + amount);
    }

    public bool IsPermanentlySterile(EntityUid uid)
    {
        return _sterileQuery.TryComp(uid, out var sterile) && sterile.Permanent;
    }

    public void MarkNonSterile(EntityUid uid)
    {
        if (IsPermanentlySterile(uid))
            return;

        RemComp<SterileComponent>(uid);

        if (!TryComp<DisposableComponent>(uid, out var disposable) || disposable.Used)
            return;

        disposable.Used = true;
        Dirty(uid, disposable);
    }

    public void Sterilize(EntityUid uid)
    {
        if (_query.TryComp(uid, out var comp))
        {
            comp.Germs = 0f;
            comp.HandGerms = 0f;
            comp.Strains.Clear();
            comp.HandStrains.Clear();
            comp.Patient = null;
        }

        if (TryComp<DisposableComponent>(uid, out var disposable) && disposable.Used)
            return;

        EnsureComp<SterileComponent>(uid);
    }

    public void Wash(EntityUid uid, float fraction)
    {
        if (!_query.TryComp(uid, out var comp))
            return;

        var keep = 1f - Math.Clamp(fraction, 0f, 1f) * WashEfficiency;
        comp.Germs *= keep;
        comp.HandGerms *= keep;
        ScaleStrains(comp.Strains, keep);
        ScaleStrains(comp.HandStrains, keep);
    }

    public void WashHands(EntityUid mob, float fraction)
    {
        SetHandsWashed(mob, fraction);

        if (!_query.TryComp(mob, out var comp))
            return;

        var keep = 1f - Math.Clamp(fraction, 0f, 1f) * WashEfficiency;
        comp.HandGerms *= keep;
        ScaleStrains(comp.HandStrains, keep);
    }

    public void Disinfect(EntityUid uid, float fraction)
    {
        if (!_query.TryComp(uid, out var comp))
            return;

        var keep = 1f - Math.Clamp(fraction, 0f, 1f);
        comp.Germs *= keep;
        comp.HandGerms *= keep;
        ScaleStrains(comp.Strains, keep);
        ScaleStrains(comp.HandStrains, keep);
    }

    public void AddStrain(EntityUid uid, int genotype, float load)
    {
        if (load < StrainMin || IsPermanentlySterile(uid))
            return;

        MarkNonSterile(uid);
        var comp = EnsureComp<ContaminationComponent>(uid);
        comp.Strains[genotype] = Math.Min(1f, Math.Max(comp.Strains.GetValueOrDefault(genotype), load));
    }

    public void AddHandStrain(EntityUid mob, int genotype, float load)
    {
        if (GetGloves(mob) is { } gloves)
        {
            AddStrain(gloves, genotype, load);
            return;
        }

        if (load < StrainMin)
            return;

        RemComp<WashedHandsComponent>(mob);
        var comp = EnsureComp<ContaminationComponent>(mob);
        comp.HandStrains[genotype] = Math.Min(1f, Math.Max(comp.HandStrains.GetValueOrDefault(genotype), load));
    }

    public Dictionary<int, float>? GetStrains(EntityUid uid)
    {
        return _query.TryComp(uid, out var comp) && comp.Strains.Count > 0 ? comp.Strains : null;
    }

    public Dictionary<int, float>? GetHandStrains(EntityUid mob)
    {
        if (GetGloves(mob) is { } gloves)
            return GetStrains(gloves);

        return _query.TryComp(mob, out var comp) && comp.HandStrains.Count > 0 ? comp.HandStrains : null;
    }

    public void TryInfectFrom(EntityUid target, Dictionary<int, float>? strains, float chance, ProtoId<DiseaseSpreadPrototype>? spread = null)
    {
        if (strains == null || strains.Count == 0 || !HasComp<DiseaseCarrierComponent>(target))
            return;

        foreach (var (genotype, load) in strains.ToArray())
        {
            _pathogen.TryInfect(target, genotype, load, chance, spread ?? PathogenSystem.ContactSpread);
        }
    }

    [SubscribeLocalEvent]
    private void OnContaminatedContact(Entity<ContaminationComponent> ent, ref ContactInteractionEvent args)
    {
        HandleContact(ent, args.Other);
    }

    [SubscribeLocalEvent]
    private void OnSterileContact(Entity<SterileComponent> ent, ref ContactInteractionEvent args)
    {
        if (!_query.HasComp(ent))
            HandleContact(ent, args.Other);
    }

    [SubscribeLocalEvent]
    private void OnGlovedContact(Entity<InventoryComponent> ent, ref ContactInteractionEvent args)
    {
        if (!_query.HasComp(ent) && HasSterileGloves(ent))
            HandleContact(ent, args.Other);
    }

    private bool HasSterileGloves(EntityUid uid)
    {
        return HasComp<InventoryComponent>(uid) && GetGloves(uid) is { } gloves && _sterileQuery.HasComp(gloves);
    }

    private bool IsParticipant(EntityUid uid)
    {
        return _query.HasComp(uid) || _sterileQuery.HasComp(uid) || HasSterileGloves(uid);
    }

    private void HandleContact(EntityUid uid, EntityUid other)
    {
        if (IsParticipant(other) && other.Id < uid.Id)
            return;

        var surfaceA = Surface(uid);
        var surfaceB = Surface(other);

        if (IsWrapped(surfaceA) || IsWrapped(surfaceB))
            return;

        if (EffectiveGerms(uid) > SterileLossThreshold)
            MarkNonSterile(surfaceB);

        if (EffectiveGerms(other) > SterileLossThreshold)
            MarkNonSterile(surfaceA);

        var a = RawGerms(uid);
        var b = RawGerms(other);
        if (MathF.Abs(a - b) >= 1f)
        {
            var (dirty, clean, diff) = a > b ? (uid, other, a - b) : (other, uid, b - a);
            AddToSurface(clean, diff * ContactShare, dirty);
            RemoveFromSurface(dirty, diff * ContactShare * 0.5f);
        }

        ExchangeStrains(uid, other);
    }

    private void ExchangeStrains(EntityUid uid, EntityUid other)
    {
        var strainsA = SurfaceStrains(uid)?.ToArray();
        var strainsB = SurfaceStrains(other)?.ToArray();

        if (strainsA != null)
        {
            foreach (var (genotype, load) in strainsA)
            {
                AddSurfaceStrain(other, genotype, load * ContactShare);
            }

            if (Surface(other) == other)
                TryInfectFrom(other, strainsA.ToDictionary(x => x.Key, x => x.Value), ContactInfectChance);
        }

        if (strainsB != null)
        {
            foreach (var (genotype, load) in strainsB)
            {
                AddSurfaceStrain(uid, genotype, load * ContactShare);
            }

            if (Surface(uid) == uid)
                TryInfectFrom(uid, strainsB.ToDictionary(x => x.Key, x => x.Value), ContactInfectChance);
        }
    }

    private Dictionary<int, float>? SurfaceStrains(EntityUid uid)
    {
        return _handsQuery.HasComp(uid) ? GetHandStrains(uid) : GetStrains(uid);
    }

    private void AddSurfaceStrain(EntityUid uid, int genotype, float load)
    {
        if (_handsQuery.HasComp(uid))
            AddHandStrain(uid, genotype, load);
        else
            AddStrain(uid, genotype, load);
    }

    private bool IsWrapped(EntityUid uid)
    {
        return TryComp<DisposableComponent>(uid, out var disposable)
            && (disposable.EquippedTick == _timing.CurTick || !_inventory.TryGetContainingSlot(uid, out _));
    }

    private EntityUid Surface(EntityUid uid)
    {
        return _handsQuery.HasComp(uid) ? GetGloves(uid) ?? uid : uid;
    }

    private float EffectiveGerms(EntityUid uid)
    {
        return _handsQuery.HasComp(uid) ? GetContactHandGerms(uid) : GetGerms(uid);
    }

    private float RawGerms(EntityUid uid)
    {
        var surface = Surface(uid);
        if (!_query.TryComp(surface, out var comp))
            return 0f;

        return surface == uid && _handsQuery.HasComp(uid) ? comp.HandGerms : comp.Germs;
    }

    private void AddToSurface(EntityUid uid, float amount, EntityUid source)
    {
        if (_handsQuery.HasComp(uid))
            ContaminateHands(uid, amount, source);
        else
            Contaminate(uid, amount, source);
    }

    private void RemoveFromSurface(EntityUid uid, float amount)
    {
        var surface = Surface(uid);
        if (!_query.TryComp(surface, out var comp))
            return;

        if (surface == uid && _handsQuery.HasComp(uid))
            comp.HandGerms = Math.Max(0f, comp.HandGerms - amount);
        else
            comp.Germs = Math.Max(0f, comp.Germs - amount);
    }

    [SubscribeLocalEvent]
    private void OnReagentTouched(ref ReagentTouchedEvent args)
    {
        if (TerminatingOrDeleted(args.Target))
            return;

        var strength = 0f;
        var sterilizing = 0f;
        foreach (var (reagent, quantity) in args.Solution.Contents)
        {
            if (!Disinfectants.TryGetValue(reagent.Prototype, out var perUnit))
                continue;

            strength += perUnit * quantity.Float();
            if (reagent.Prototype == SterilizingReagent)
                sterilizing += quantity.Float();
        }

        if (strength <= 0f)
            return;

        var fraction = Math.Clamp(strength, 0f, 1f);
        if (HasComp<InventoryComponent>(args.Target))
        {
            Disinfect(args.Target, fraction);
            var slots = _inventory.GetSlotEnumerator(args.Target);
            while (slots.NextItem(out var worn))
            {
                Disinfect(worn, fraction);
            }
        }
        else
        {
            Disinfect(args.Target, fraction);
            if (sterilizing >= SterilizeUnits)
                Sterilize(args.Target);
        }

        if (sterilizing <= 0f || !TryComp<BodyComponent>(args.Target, out var body))
            return;

        var prep = EnsureComp<SurgicalPrepComponent>(args.Target);
        prep.ExpiresAt = _timing.CurTime + PrepDuration;
        Dirty(args.Target, prep);
        foreach (var (_, _, infection) in _body.GetBodyChildrenWithComponent<SiteInfectionComponent>(args.Target, body))
        {
            infection.Sanitization += sterilizing * PrepSanitizationPerUnit;
        }
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<ContaminationComponent> ent, ref ExaminedEvent args)
    {
        if (HasComp<MobStateComponent>(ent) || ent.Comp.Germs < 50f)
            return;

        args.PushMarkup(Loc.GetString(ent.Comp.Germs >= 80f ? "contamination-examine-filthy" : "contamination-examine-grimy"));
    }
}
