using System.Numerics;
using Content.Goobstation.Common.Forensics;
using Content.Goobstation.Server.Contamination;
using Content.Goobstation.Server.NPC.Queries.Considerations;
using Content.Goobstation.Server.Splatter;
using Content.Goobstation.Shared.Splatter;
using Content.Goobstation.Shared.Stains;
using Content.Server.Atmos.Components;
using Content.Server.Chemistry.TileReactions;
using Content.Server.Forensics;
using Content.Server.NPC.Systems;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Clothing.Components;
using Content.Shared.Forensics;
using Content.Shared.Forensics.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Stains;

public sealed partial class StainSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SplatterSystem _splatter = default!;
    [Dependency] private ContaminationSystem _contamination = default!;

    private const float MinIntensity = 0.01f;
    private const float FlickMinIntensity = 0.08f;
    private const float FlickFraction = 0.65f;
    private const float TouchStainFraction = 0.5f;
    private const float TouchStainMax = 10f;
    private const float BodyCapacity = 35f;
    private const float ResidueShare = 0.85f;
    private const float TouchWashPerUnit = 0.1f;

    private static readonly TimeSpan FlickCooldown = TimeSpan.FromSeconds(1.5);
    private static readonly SoundSpecifier FlickSound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg", AudioParams.Default.WithVolume(-6f).WithVariation(0.15f));

    private static readonly (string Slot, float Weight)[] BodyLayers =
    {
        ("outerClothing", 1f), ("jumpsuit", 0.85f), ("back", 0.9f), ("belt", 0.9f), ("neck", 0.9f),
        ("suitstorage", 0.8f), ("gloves", 0.6f), ("shoes", 0.35f),
    };

    private static readonly (string Slot, float Weight)[] HandLayers =
    {
        ("gloves", 1f), ("outerClothing", 0.25f), ("jumpsuit", 0.2f),
    };

    private static readonly (string Slot, float Weight)[] FeetLayers =
    {
        ("shoes", 1f), ("jumpsuit", 0.25f), ("outerClothing", 0.15f),
    };

    private static readonly (string Slot, float Weight)[] HeadLayers =
    {
        ("head", 1f), ("mask", 1f), ("eyes", 0.8f), ("neck", 0.4f),
    };

    private static readonly string[] BodyCover = { "outerClothing", "jumpsuit" };
    private static readonly string[] HandCover = { "gloves" };
    private static readonly string[] FeetCover = { "shoes" };
    private static readonly string[] HeadCover = { "head", "mask" };
    private const float CoveredSkinWeight = 0.35f;
    private static readonly string[] HandSlots = { "gloves" };
    private static readonly string[] FaceSlots = { "head", "mask", "eyes" };
    private static readonly string[] SealedSuitCovers = { "jumpsuit", "shoes" };
    private static readonly string[] SealedHelmetCovers = { "mask", "eyes" };

    private readonly HashSet<EntityUid> _nearby = new();
    private readonly HashSet<string> _covered = new();

    private EntityQuery<StainableComponent> _stainQuery;
    private EntityQuery<ItemComponent> _itemQuery;
    private EntityQuery<MobStateComponent> _mobQuery;
    private EntityQuery<InventoryComponent> _inventoryQuery;

    public override void Initialize()
    {
        base.Initialize();

        _stainQuery = GetEntityQuery<StainableComponent>();
        _itemQuery = GetEntityQuery<ItemComponent>();
        _mobQuery = GetEntityQuery<MobStateComponent>();
        _inventoryQuery = GetEntityQuery<InventoryComponent>();
    }

    public bool Stains(ReagentPrototype reagent)
    {
        return reagent.EvaporationSpeed <= FixedPoint2.Zero && !Cleans(reagent);
    }

    public bool Cleans(ReagentPrototype reagent)
    {
        foreach (var reaction in reagent.TileReactions)
        {
            if (reaction is CleanTileReaction)
                return true;
        }

        return false;
    }

    public bool CanHoldStain(EntityUid uid)
    {
        return _itemQuery.HasComp(uid) || _mobQuery.HasComp(uid);
    }

    public bool Stain(EntityUid target, Solution source, float amount)
    {
        if (amount <= 0f || source.Volume <= FixedPoint2.Zero || !CanHoldStain(target))
            return false;

        var staining = new Solution();
        foreach (var (reagent, quantity) in source.Contents)
        {
            if (_proto.TryIndex<ReagentPrototype>(reagent.Prototype, out var proto) && Stains(proto))
                staining.AddReagent(reagent, quantity);
        }

        if (staining.Volume <= FixedPoint2.Zero)
            return false;

        staining.ScaleTo(FixedPoint2.New(amount));

        if (!_stainQuery.TryComp(target, out var comp))
        {
            comp = AddComp<StainableComponent>(target);
            comp.MaxVolume = FixedPoint2.New(Capacity(target));
        }

        if (!_mobQuery.HasComp(target))
            AddDna((target, comp), staining);

        comp.Reagents.AddSolution(staining, _proto);
        if (comp.Reagents.Volume > comp.MaxVolume)
            comp.Reagents.ScaleTo(comp.MaxVolume);

        UpdateAppearance((target, comp));
        return true;
    }

    private float Capacity(EntityUid uid)
    {
        if (_mobQuery.HasComp(uid) || HasComp<ClothingComponent>(uid) || !_itemQuery.TryComp(uid, out var item))
            return BodyCapacity;

        return item.Size.Id switch
        {
            "Tiny" => 4f,
            "Small" => 7f,
            "Normal" => 12f,
            "Large" => 18f,
            "Huge" => 25f,
            _ => 30f,
        };
    }

    public void StainMob(EntityUid mob, Solution source, float amount, StainRegion region)
    {
        var (layers, cover) = Layers(region);
        foreach (var (slot, weight) in layers)
        {
            if (_inventory.TryGetSlotEntity(mob, slot, out var worn))
                Stain(worn.Value, source, amount * weight);
        }

        var covered = false;
        foreach (var slot in cover)
        {
            covered |= _inventory.TryGetSlotEntity(mob, slot, out _);
        }

        Stain(mob, source, covered ? amount * CoveredSkinWeight : amount);
    }

    public void StainAt(EntityCoordinates coordinates, float radius, Solution source, float amount, EntityUid? exclude)
    {
        _nearby.Clear();
        _lookup.GetEntitiesInRange(coordinates, radius, _nearby, LookupFlags.Dynamic | LookupFlags.Sundries);
        foreach (var uid in _nearby)
        {
            if (uid == exclude)
                continue;

            if (_inventoryQuery.HasComp(uid))
                StainMob(uid, source, amount, StainRegion.Body);
            else
                Stain(uid, source, amount);
        }
    }

    public float Wash(EntityUid target, float fraction)
    {
        _contamination.Wash(target, fraction);

        if (!_stainQuery.TryComp(target, out var comp) || comp.Reagents.Volume <= FixedPoint2.Zero)
            return 0f;

        var before = comp.Reagents.Volume.Float();
        var bloodBefore = BloodVolume(comp.Reagents);
        if (fraction >= 1f)
            comp.Reagents.RemoveAllSolution();
        else
            comp.Reagents.ScaleSolution(1f - Math.Clamp(fraction, 0f, 1f));

        if (comp.Reagents.Volume < FixedPoint2.New(0.05f))
            comp.Reagents.RemoveAllSolution();

        var bloodRemoved = bloodBefore - BloodVolume(comp.Reagents);
        if (bloodRemoved > FixedPoint2.Zero)
            comp.ResidueVolume = FixedPoint2.Min(comp.MaxVolume, comp.ResidueVolume + bloodRemoved * ResidueShare);

        UpdateAppearance((target, comp));
        return before - comp.Reagents.Volume.Float();
    }

    public void CleanResidue(EntityUid target, float fraction)
    {
        if (!_stainQuery.TryComp(target, out var comp) || comp.ResidueVolume <= FixedPoint2.Zero)
            return;

        comp.ResidueVolume *= 1f - Math.Clamp(fraction, 0f, 1f);
        if (comp.ResidueVolume < FixedPoint2.New(0.05f))
        {
            comp.ResidueVolume = FixedPoint2.Zero;
            comp.ResidueDna.Clear();
        }

        UpdateAppearance((target, comp));
    }

    public void Scrub(EntityUid target)
    {
        Wash(target, 1f);
        CleanResidue(target, 1f);
    }

    [SubscribeLocalEvent]
    private void OnCleanableCheck(Entity<StainableComponent> ent, ref ForensicsCleanableEvent args)
    {
        if (ent.Comp.Reagents.Volume > FixedPoint2.Zero || ent.Comp.ResidueVolume > FixedPoint2.Zero)
            args.Cleanable = true;
    }

    [SubscribeLocalEvent]
    private void OnSoapScrubbed(Entity<CleansForensicsComponent> ent, ref CleanForensicsDoAfterEvent args)
    {
        if (args.Cancelled || args.Target is not { } target)
            return;

        Scrub(target);
    }

    public void CleanForensics(EntityUid target, bool fingerprints, bool fibers, bool dna, bool residues)
    {
        if (!TryComp<ForensicsComponent>(target, out var forensics))
            return;

        if (fingerprints)
            forensics.Fingerprints.Clear();

        if (fibers)
            forensics.Fibers.Clear();

        if (dna && forensics.CanDnaBeCleaned)
            forensics.DNAs.Clear();

        if (residues)
            forensics.Residues.Clear();

        Dirty(target, forensics);
    }

    public bool RevealDna(Entity<StainableComponent> ent)
    {
        if (ent.Comp.ResidueVolume <= FixedPoint2.Zero || ent.Comp.ResidueDna.Count == 0)
            return false;

        var forensics = EnsureComp<ForensicsComponent>(ent);
        var now = _timing.CurTime;
        var revealed = false;
        foreach (var dna in ent.Comp.ResidueDna)
        {
            if (HasDna(forensics, dna))
                continue;

            forensics.DNAs.Add((dna, now));
            revealed = true;
        }

        if (revealed)
            Dirty(ent, forensics);

        return revealed;
    }

    private static bool HasDna(ForensicsComponent forensics, string dna)
    {
        foreach (var (existing, _) in forensics.DNAs)
        {
            if (existing == dna)
                return true;
        }

        return false;
    }

    private void AddDna(Entity<StainableComponent> target, Solution staining)
    {
        ForensicsComponent? forensics = null;
        var now = _timing.CurTime;
        foreach (var (reagent, _) in staining.Contents)
        {
            if (reagent.Data is not { } data)
                continue;

            foreach (var entry in data)
            {
                if (entry is not DnaData dna || string.IsNullOrEmpty(dna.DNA))
                    continue;

                if (_splatter.IsBloodReagent(reagent.Prototype))
                    target.Comp.ResidueDna.Add(dna.DNA);

                forensics ??= EnsureComp<ForensicsComponent>(target);
                if (!HasDna(forensics, dna.DNA))
                    forensics.DNAs.Add((dna.DNA, now));
            }
        }

        if (forensics != null)
            Dirty(target, forensics);
    }

    private FixedPoint2 BloodVolume(Solution solution)
    {
        var total = FixedPoint2.Zero;
        foreach (var (reagent, quantity) in solution.Contents)
        {
            if (_splatter.IsBloodReagent(reagent.Prototype))
                total += quantity;
        }

        return total;
    }

    public void WashMob(EntityUid mob, float fraction, bool held, bool exposedOnly = false)
    {
        WashMob(mob, fraction, fraction, held ? fraction : 0f, exposedOnly);
    }

    public void WashMob(EntityUid mob, float skinFraction, float wornFraction, float heldFraction, bool exposedOnly)
    {
        _covered.Clear();
        if (exposedOnly)
            CollectCovered(mob);

        if (!_covered.Contains("jumpsuit"))
            Wash(mob, skinFraction);

        var slots = _inventory.GetSlotEnumerator(mob);
        while (slots.NextItem(out var worn, out var slot))
        {
            if (!_covered.Contains(slot.Name))
                Wash(worn, wornFraction);
        }

        if (heldFraction <= 0f)
            return;

        foreach (var item in _hands.EnumerateHeld(mob))
        {
            Wash(item, heldFraction);
        }
    }

    public void WashHands(EntityUid mob, float fraction)
    {
        _contamination.WashHands(mob, fraction);

        foreach (var slot in HandSlots)
        {
            if (!_inventory.TryGetSlotEntity(mob, slot, out var worn))
                continue;

            Wash(worn.Value, fraction);
            CleanForensics(worn.Value, false, false, false, true);
        }

        Wash(mob, fraction * 0.5f);
        CleanForensics(mob, false, false, false, true);
    }

    public void WashFace(EntityUid mob, float fraction)
    {
        _contamination.WashFace(mob, fraction);

        foreach (var slot in FaceSlots)
        {
            if (_inventory.TryGetSlotEntity(mob, slot, out var worn))
                Wash(worn.Value, fraction);
        }

        Wash(mob, fraction * 0.35f);
    }

    private void CollectCovered(EntityUid mob)
    {
        var slots = _inventory.GetSlotEnumerator(mob);
        while (slots.NextItem(out var worn, out var slot))
        {
            if (TryComp<StainCoverComponent>(worn, out var cover))
            {
                _covered.UnionWith(cover.Slots);
                continue;
            }

            if (!HasComp<PressureProtectionComponent>(worn))
                continue;

            if (slot.Name == "outerClothing")
                _covered.UnionWith(SealedSuitCovers);
            else if (slot.Name == "head")
                _covered.UnionWith(SealedHelmetCovers);
        }
    }

    public bool IsStained(EntityUid uid)
    {
        return _stainQuery.TryComp(uid, out var comp) && comp.Intensity > MinIntensity;
    }

    public bool HasBlood(EntityUid uid)
    {
        if (!_stainQuery.TryComp(uid, out var comp))
            return false;

        foreach (var (reagent, _) in comp.Reagents.Contents)
        {
            if (_splatter.IsBloodReagent(reagent.Prototype))
                return true;
        }

        return false;
    }

    public bool HasBloodOnPerson(EntityUid mob)
    {
        if (HasBlood(mob))
            return true;

        var slots = _inventory.GetSlotEnumerator(mob);
        while (slots.NextItem(out var worn))
        {
            if (HasBlood(worn))
                return true;
        }

        foreach (var held in _hands.EnumerateHeld(mob))
        {
            if (HasBlood(held))
                return true;
        }

        return false;
    }

    public float WashVolume(EntityUid target, float amount)
    {
        if (amount <= 0f || !_stainQuery.TryComp(target, out var comp) || comp.Reagents.Volume <= FixedPoint2.Zero)
            return 0f;

        return Wash(target, amount / comp.Reagents.Volume.Float());
    }

    public void WashPersonVolume(EntityUid mob, float amount)
    {
        amount -= WashVolume(mob, amount);

        var slots = _inventory.GetSlotEnumerator(mob);
        while (amount > 0f && slots.NextItem(out var worn))
        {
            amount -= WashVolume(worn, amount);
        }

        foreach (var held in _hands.EnumerateHeld(mob))
        {
            if (amount <= 0f)
                break;

            amount -= WashVolume(held, amount);
        }
    }

    public bool WashEntity(EntityUid uid, float skinFraction, float wornFraction, float heldFraction)
    {
        if (_inventoryQuery.HasComp(uid))
        {
            CleanForensics(uid, false, false, false, true);
            WashMob(uid, skinFraction, wornFraction, heldFraction, true);
            return true;
        }

        if (_mobQuery.HasComp(uid))
        {
            Wash(uid, skinFraction);
            return true;
        }

        if (_itemQuery.HasComp(uid))
        {
            Wash(uid, heldFraction);
            return true;
        }

        return false;
    }

    [SubscribeLocalEvent]
    private void OnUtilityScore(ref UtilityConsiderationScoreEvent args)
    {
        if (args.Handled || args.Consideration is not TargetBloodStainedCon)
            return;

        args.Handled = true;
        args.Score = HasBloodOnPerson(args.Target) ? 1f : 0f;
    }

    [SubscribeLocalEvent]
    private void OnReagentTouched(ref ReagentTouchedEvent args)
    {
        if (args.Solution.Volume <= FixedPoint2.Zero || TerminatingOrDeleted(args.Target))
            return;

        var stain = FixedPoint2.Zero;
        var clean = FixedPoint2.Zero;
        foreach (var (reagent, quantity) in args.Solution.Contents)
        {
            if (!_proto.TryIndex<ReagentPrototype>(reagent.Prototype, out var proto))
                continue;

            if (Stains(proto))
                stain += quantity;
            else
                clean += quantity;
        }

        if (clean > FixedPoint2.Zero)
        {
            var fraction = Math.Clamp(clean.Float() * TouchWashPerUnit, 0f, 1f);
            if (HasCleaner(args.Solution))
                CleanResidue(args.Target, fraction);

            if (_inventoryQuery.HasComp(args.Target))
                WashMob(args.Target, fraction, false);
            else
                Wash(args.Target, fraction);
        }

        if (stain <= FixedPoint2.Zero)
            return;

        var amount = MathF.Min(stain.Float() * TouchStainFraction, TouchStainMax);
        if (_inventoryQuery.HasComp(args.Target))
            StainMob(args.Target, args.Solution, amount, StainRegion.Body);
        else
            Stain(args.Target, args.Solution, amount);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<StainableComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract
            || !args.CanAccess
            || ent.Comp.Intensity < FlickMinIntensity
            || !HasComp<MeleeWeaponComponent>(ent)
            || !_hands.IsHolding(args.User, ent))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("stain-flick-verb"),
            Priority = -1,
            Act = () => Flick(ent, user),
        });
    }

    public void Flick(Entity<StainableComponent> ent, EntityUid user)
    {
        var now = _timing.CurTime;
        if (now < ent.Comp.NextFlick || ent.Comp.Intensity < FlickMinIntensity)
            return;

        ent.Comp.NextFlick = now + FlickCooldown;

        var pool = ent.Comp.Reagents.Clone();
        pool.ScaleSolution(FlickFraction);
        var color = pool.GetColor(_proto);
        var count = 3 + (int) (ent.Comp.Intensity * 7f);

        if (_splatter.TryCreateSpray(user, _splatter.StyleFor(pool), color, pool, _random.Next(), out var spray))
        {
            var facing = _transform.GetWorldRotation(user).ToWorldVec();
            var side = new Vector2(-facing.Y, facing.X) * 0.18f;
            var ground = facing * 0.15f + side;
            const float height = 0.3f;
            var baseAngle = MathF.Atan2(facing.Y, facing.X);
            for (var i = 0; i < count; i++)
            {
                var angle = baseAngle + (spray.NextFloat() - spray.NextFloat()) * 0.55f;
                var distance = 0.4f + spray.NextFloat() * (0.6f + ent.Comp.Intensity);
                var target = spray.Origin + ground + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                var shape = distance > 0.7f ? SplatterShape.Streak : SplatterShape.Drop;
                spray.Add(ground, height, target, 0.12f + distance * 0.18f, shape);
            }

            spray.Direction = facing;
            spray.EmitOffset = ground;
            spray.EmitHeight = height;
            spray.Mist = 0.15f;
            _splatter.Launch(spray);
        }

        Wash(ent, FlickFraction);
        _audio.PlayPvs(FlickSound, user);
        _popup.PopupEntity(Loc.GetString("stain-flick-others", ("user", Identity.Entity(user, EntityManager)), ("item", ent.Owner)),
            user,
            Robust.Shared.Player.Filter.PvsExcept(user),
            true);
        _popup.PopupEntity(Loc.GetString("stain-flick-self", ("item", ent.Owner)), user, user);
    }

    private bool HasCleaner(Solution solution)
    {
        foreach (var (reagent, _) in solution.Contents)
        {
            if (_proto.TryIndex<ReagentPrototype>(reagent.Prototype, out var proto) && Cleans(proto))
                return true;
        }

        return false;
    }

    private void UpdateAppearance(Entity<StainableComponent> ent)
    {
        var comp = ent.Comp;
        var max = comp.MaxVolume > FixedPoint2.Zero ? comp.MaxVolume.Float() : 1f;
        var intensity = Math.Clamp(comp.Reagents.Volume.Float() / max, 0f, 1f);
        var blood = Math.Clamp(BloodVolume(comp.Reagents).Float() / max, 0f, 1f);
        var residue = Math.Clamp(comp.ResidueVolume.Float() / max, 0f, 1f);

        var color = comp.Reagents.Volume > FixedPoint2.Zero ? comp.Reagents.GetColor(_proto).WithAlpha(1f) : Color.Transparent;
        if (MathF.Abs(intensity - comp.Intensity) < 0.005f
            && MathF.Abs(blood - comp.Blood) < 0.005f
            && MathF.Abs(residue - comp.Residue) < 0.005f
            && color == comp.Color)
            return;

        comp.Intensity = intensity;
        comp.Blood = blood;
        comp.Residue = residue;
        comp.Color = color;
        Dirty(ent);
    }

    private static ((string Slot, float Weight)[] Layers, string[] Cover) Layers(StainRegion region)
    {
        return region switch
        {
            StainRegion.Hands => (HandLayers, HandCover),
            StainRegion.Feet => (FeetLayers, FeetCover),
            StainRegion.Head => (HeadLayers, HeadCover),
            _ => (BodyLayers, BodyCover),
        };
    }
}
