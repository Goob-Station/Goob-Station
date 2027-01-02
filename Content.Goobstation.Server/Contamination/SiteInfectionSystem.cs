using Content.Goobstation.Server.Disease;
using Content.Goobstation.Shared.Contamination;
using Content.Goobstation.Shared.Disease.Components;
using Content.Goobstation.Shared.Disposable;
using Content.Goobstation.Shared.Disease.Systems;
using Content.Shared._Shitmed.Body.Part;
using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared._Shitmed.Medical.Surgery.Consciousness.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Pain;
using Content.Shared._Shitmed.Medical.Surgery.Pain.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Steps.Parts;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Systems;
using Content.Shared._Shitmed.Surgery;
using Content.Server.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Temperature.Components;
using Content.Goobstation.Shared.Splatter;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Contamination;

public sealed partial class SiteInfectionSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ContaminationSystem _contamination = default!;
    [Dependency] private ConsciousnessSystem _consciousness = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PainSystem _pain = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedDiseaseSystem _disease = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private WoundSystem _wounds = default!;
    [Dependency] private PathogenSystem _pathogen = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    public const float MaxLevel = 100f;
    public const float LocalThreshold = 25f;
    public const float SpreadingThreshold = 50f;
    public const float SepticThreshold = 75f;
    public const float NecroticThreshold = 95f;
    public const float NecroticFloor = 90f;

    private const float SeedFactor = 0.4f;
    private const float SurgeryLevelCap = 40f;
    private const float ClosedSiteFactor = 0.2f;
    private const float OperatingTableFactor = 0.6f;
    private const float PrepFactor = 0.3f;
    private const float SkinShare = 0.25f;
    private const float PickupBase = 10f;
    private const float PickupShare = 0.5f;
    private const float NoMaskDroplets = 15f;
    private const float UsedMaskDroplets = 6f;
    private const float OtherMaskDroplets = 4f;
    private const float FreshMaskDroplets = 1f;
    private const float MessPerEntity = 3f;
    private const float MessCap = 30f;
    private const float MessRange = 1.5f;
    private const float OpenSiteStrainChance = 0.5f;
    private const float ClosedSiteStrainChance = 0.15f;

    private const float ImmuneClearPerSecond = 0.05f;
    private const float GrowthTime = 1800f;
    private const float SanitizationPerSecond = 0.5f;
    private const float SpreadPerSecond = 0.0015f;
    private const float WoundSeedPerSecond = 0.0006f;
    private const float CryoTemperature = 260f;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan WoundInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PainDuration = TimeSpan.FromSeconds(6);
    private const string PainIdentifier = "SiteInfection";

    private static readonly EntProtoId Sepsis = "DiseaseSepsis";
    private static readonly ProtoId<DamageTypePrototype> Poison = "Poison";
    private static readonly ProtoId<TraumaTypePrototype> Shrapnel = "Shrapnel";
    private static readonly TimeSpan SepsisRetry = TimeSpan.FromSeconds(30);

    private readonly HashSet<EntityUid> _mess = new();
    private readonly HashSet<int> _patientStrains = new();
    private readonly List<Entity<SiteInfectionComponent>> _infections = new();

    private TimeSpan _nextUpdate;
    private TimeSpan _nextWoundUpdate;

    [SubscribeLocalEvent]
    private void OnSurgeryContamination(Entity<SurgeryTargetComponent> ent, ref SurgeryStepContaminationEvent args)
    {
        if (IsImmune(ent) || !CanInfect(args.Part))
            return;

        var sanitizeEv = new SurgerySanitizationEvent();
        RaiseLocalEvent(args.User, sanitizeEv);
        var sanitized = sanitizeEv.Handled;

        var hands = sanitized ? 0f : _contamination.GetSurgeryHandGerms(args.User, args.Body);
        var tool = args.Tool == args.User || sanitized ? hands : _contamination.GetSurgeryGerms(args.Tool, args.Body);
        var skin = _contamination.GetSkinGerms(args.Body);
        var droplets = sanitized ? 0f : MaskDroplets(args.User);
        var dose = Math.Max(hands, tool) + skin * SkinShare + Mess(args.Body) + droplets;

        var open = HasComp<IncisionOpenComponent>(args.Part);
        if (!open)
            dose *= ClosedSiteFactor;

        if (!sanitized)
        {
            var chance = open ? OpenSiteStrainChance : ClosedSiteStrainChance;
            var spread = open ? PathogenSystem.BloodSpread : PathogenSystem.ContactSpread;
            _contamination.TryInfectFrom(args.Body, _contamination.GetHandStrains(args.User), chance, spread);
            if (args.Tool != args.User)
                _contamination.TryInfectFrom(args.Body, _contamination.GetStrains(args.Tool), chance, spread);
        }

        if (TryComp<BuckleComponent>(args.Body, out var buckle) && HasComp<OperatingTableComponent>(buckle.BuckledTo))
            dose *= OperatingTableFactor;

        if (TryComp<SurgicalPrepComponent>(args.Body, out var prep) && prep.ExpiresAt > _timing.CurTime)
            dose *= PrepFactor;

        Seed(args.Part, dose * SeedFactor, SurgeryLevelCap);

        if (sanitized)
            return;

        var level = TryComp<SiteInfectionComponent>(args.Part, out var infection) ? infection.Level : 0f;
        var pickup = PickupBase + level * PickupShare + skin * SkinShare;
        _contamination.PickUpHandsFromPatient(args.User, args.Body, pickup);
        if (args.Tool != args.User)
            _contamination.PickUpFromPatient(args.Tool, args.Body, pickup);

        if (!open || !TryComp<DiseaseCarrierComponent>(args.Body, out var carrier))
            return;

        _patientStrains.Clear();
        _pathogen.CollectGenotypes((args.Body, carrier), _patientStrains);
        foreach (var genotype in _patientStrains)
        {
            _contamination.AddHandStrain(args.User, genotype, 1f);
            if (args.Tool != args.User)
                _contamination.AddStrain(args.Tool, genotype, 1f);
        }
    }

    private bool CanInfect(EntityUid part)
    {
        return TryComp<BodyPartComponent>(part, out var comp) && comp.PartComposition == BodyPartComposition.Organic;
    }

    private float MaskDroplets(EntityUid user)
    {
        if (!HasComp<RespiratorComponent>(user))
            return 0f;

        if (!_inventory.TryGetSlotEntity(user, "mask", out var mask))
            return NoMaskDroplets;

        if (TryComp<DisposableComponent>(mask, out var disposable))
            return disposable.Used ? UsedMaskDroplets : FreshMaskDroplets;

        return OtherMaskDroplets;
    }

    private float Mess(EntityUid body)
    {
        _mess.Clear();
        _lookup.GetEntitiesInRange(Transform(body).Coordinates, MessRange, _mess, LookupFlags.Static | LookupFlags.Sundries | LookupFlags.Dynamic);

        var mess = 0f;
        foreach (var uid in _mess)
        {
            if (HasComp<PuddleComponent>(uid) || HasComp<SplatterComponent>(uid))
                mess += MessPerEntity;
        }

        return Math.Min(mess, MessCap);
    }

    public void Seed(EntityUid part, float amount, float cap = MaxLevel)
    {
        if (amount <= 0.1f || !CanInfect(part))
            return;

        var infection = EnsureComp<SiteInfectionComponent>(part);
        infection.Level = Math.Max(infection.Level, Math.Min(cap, infection.Level + amount));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now >= _nextWoundUpdate)
        {
            _nextWoundUpdate = now + WoundInterval;
            UpdateWounds((float) WoundInterval.TotalSeconds);
        }

        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;

        var preps = EntityQueryEnumerator<SurgicalPrepComponent>();
        while (preps.MoveNext(out var uid, out var prep))
        {
            if (prep.ExpiresAt <= now)
                RemCompDeferred<SurgicalPrepComponent>(uid);
        }

        _infections.Clear();
        var query = EntityQueryEnumerator<SiteInfectionComponent>();
        while (query.MoveNext(out var uid, out var infection))
        {
            _infections.Add((uid, infection));
        }

        foreach (var infection in _infections)
        {
            UpdateInfection(infection, (float) UpdateInterval.TotalSeconds, now);
        }
    }

    private void UpdateInfection(Entity<SiteInfectionComponent> ent, float dt, TimeSpan now)
    {
        if (!TryComp<BodyPartComponent>(ent, out var part) || part.Body is not { } body)
            return;

        if (IsImmune(body))
        {
            CureSepsis(body);
            RemComp<SiteInfectionComponent>(ent);
            return;
        }

        if (TryComp<TemperatureComponent>(body, out var temperature) && temperature.CurrentTemperature < CryoTemperature)
            return;

        if (TryComp<MobStateComponent>(body, out var mobState) && _mobState.IsDead(body, mobState))
            return;

        var metabolism = new GetMetabolicMultiplierEvent();
        RaiseLocalEvent(body, ref metabolism);
        if (metabolism.Multiplier > 0f)
            dt /= metabolism.Multiplier;

        var comp = ent.Comp;
        if (comp.Sanitization > 0f)
        {
            var amount = SanitizationPerSecond * dt;
            comp.Sanitization = Math.Max(0f, comp.Sanitization - amount);
            comp.Level -= amount;
        }
        else if (comp.Level < LocalThreshold && comp.Stage != SiteInfectionStage.Necrotic)
        {
            comp.Level -= ImmuneClearPerSecond * dt;
        }
        else
        {
            comp.Level *= MathF.Exp(dt / GrowthTime);
        }

        var floor = comp.Stage == SiteInfectionStage.Necrotic ? NecroticFloor : 0f;
        comp.Level = Math.Clamp(comp.Level, floor, MaxLevel);

        if (comp.Level <= 0f)
        {
            RemComp<SiteInfectionComponent>(ent);
            return;
        }

        SetStage(ent, GetStage(comp));
        ApplyEffects(ent, part, body, dt, now);
    }

    private static SiteInfectionStage GetStage(SiteInfectionComponent comp)
    {
        if (comp.Stage == SiteInfectionStage.Necrotic || comp.Level >= NecroticThreshold)
            return SiteInfectionStage.Necrotic;

        return comp.Level switch
        {
            >= SepticThreshold => SiteInfectionStage.Septic,
            >= SpreadingThreshold => SiteInfectionStage.Spreading,
            >= LocalThreshold => SiteInfectionStage.Local,
            _ => SiteInfectionStage.Colonized,
        };
    }

    private void SetStage(Entity<SiteInfectionComponent> ent, SiteInfectionStage stage)
    {
        if (ent.Comp.Stage == stage)
            return;

        ent.Comp.Stage = stage;
        Dirty(ent);
    }

    private void ApplyEffects(Entity<SiteInfectionComponent> ent, BodyPartComponent part, EntityUid body, float dt, TimeSpan now)
    {
        var stage = ent.Comp.Stage;
        if (stage == SiteInfectionStage.Colonized)
            return;

        var pain = stage switch
        {
            SiteInfectionStage.Local => 5,
            SiteInfectionStage.Spreading => 12,
            _ => 20,
        };
        ApplyPain(body, ent, pain);

        if (stage >= SiteInfectionStage.Spreading)
            Spread(ent, part, dt);

        if (stage >= SiteInfectionStage.Septic)
        {
            if (now >= ent.Comp.NextSepsisAttempt)
            {
                ent.Comp.NextSepsisAttempt = now + SepsisRetry;
                _disease.TryInfect(body, Sepsis, out _);
            }

            var damage = stage == SiteInfectionStage.Necrotic ? 0.2f * dt : 0.05f * dt;
            _damageable.TryChangeDamage(body, new DamageSpecifier(_proto.Index(Poison), FixedPoint2.New(damage)), true, interruptsDoAfters: false);
        }

        if (now < ent.Comp.NextMessage)
            return;

        ent.Comp.NextMessage = now + TimeSpan.FromSeconds(_random.Next(60, 150));
        var message = Loc.GetString($"site-infection-stage-{stage.ToString().ToLowerInvariant()}", ("part", PartName(part)));
        _popup.PopupEntity(message, body, body, PopupType.SmallCaution);
    }

    private string PartName(BodyPartComponent part)
    {
        return Loc.GetString("site-infection-part",
            ("symmetry", part.Symmetry.ToString()),
            ("type", part.PartType.ToString().ToLowerInvariant()));
    }

    private void ApplyPain(EntityUid body, EntityUid part, int amount)
    {
        if (!_consciousness.TryGetNerveSystem(body, out var nerveSys))
            return;

        if (!_pain.TryChangePainModifier(nerveSys.Value.Owner, part, PainIdentifier, FixedPoint2.New(amount), nerveSys, PainDuration))
            _pain.TryAddPainModifier(nerveSys.Value.Owner, part, PainIdentifier, FixedPoint2.New(amount), PainDamageTypes.WoundPain, nerveSys, PainDuration);
    }

    private void Spread(Entity<SiteInfectionComponent> ent, BodyPartComponent part, float dt)
    {
        var amount = (ent.Comp.Level - SpreadingThreshold) * SpreadPerSecond * dt;
        if (_body.GetParentPartOrNull(ent) is { } parent)
            Seed(parent, amount);

        foreach (var (child, _) in _body.GetBodyPartChildren(ent, part))
        {
            Seed(child, amount);
        }
    }

    private void UpdateWounds(float dt)
    {
        var mobs = EntityQueryEnumerator<MobStateComponent, InventoryComponent>();
        while (mobs.MoveNext(out var uid, out var mobState, out _))
        {
            if (_mobState.IsDead(uid, mobState) || IsImmune(uid))
                continue;

            var skin = _contamination.GetSkinGerms(uid);
            foreach (var (partUid, part) in _body.GetBodyChildren(uid))
            {
                if (part.PartComposition != BodyPartComposition.Organic || !HasOpenWound(partUid))
                    continue;

                var source = Math.Max(skin, CoveringGerms(uid, part.PartType));
                Seed(partUid, source * WoundSeedPerSecond * dt);
            }
        }
    }

    private bool HasOpenWound(EntityUid part)
    {
        if (_trauma.HasWoundableTrauma(part, Shrapnel))
            return true;

        foreach (var wound in _wounds.GetWoundableWounds(part))
        {
            if (wound.Comp.IsScar)
                continue;

            if (TryComp<BleedInflicterComponent>(wound, out var bleed) && bleed.IsBleeding)
                return true;

            if (wound.Comp.DamageGroup?.Id == "Burn" && wound.Comp.WoundSeverity >= WoundSeverity.Moderate)
                return true;
        }

        return false;
    }

    private float CoveringGerms(EntityUid mob, BodyPartType type)
    {
        string[] slots = type switch
        {
            BodyPartType.Head => new[] { "head", "mask" },
            BodyPartType.Hand => new[] { "gloves" },
            BodyPartType.Foot => new[] { "shoes" },
            _ => new[] { "outerClothing", "jumpsuit" },
        };

        var germs = 0f;
        foreach (var slot in slots)
        {
            if (_inventory.TryGetSlotEntity(mob, slot, out var item) && !_contamination.IsSterile(item.Value))
                germs = Math.Max(germs, _contamination.GetGerms(item.Value) - ContaminationSystem.NonSterileBaseline);
        }

        return germs;
    }
}
