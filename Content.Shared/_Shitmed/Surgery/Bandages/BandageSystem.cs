using System.Diagnostics.CodeAnalysis;
using Content.Shared._Shitmed.Body;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Systems;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Administration.Logs;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.IdentityManagement;
using Content.Shared.Medical;
using Content.Shared.Medical.Healing;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._Shitmed.Medical.Surgery.Bandages;

public sealed partial class BandageSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private WoundSystem _wound = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);
    private static readonly ProtoId<DamageTypePrototype>[] TearingDamage = { "Slash", "Piercing" };
    private const float TearMultiplier = 1.5f;
    private const float BloodyFraction = 0.5f;

    private readonly List<(Entity<BandagedLimbComponent> Limb, EntityUid? Body)> _limbs = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient || _timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _limbs.Clear();
        var query = EntityQueryEnumerator<BandagedLimbComponent, BodyPartComponent>();
        while (query.MoveNext(out var uid, out var bandaged, out var part))
        {
            _limbs.Add(((uid, bandaged), part.Body));
        }

        foreach (var (limb, body) in _limbs)
        {
            UpdateLimb(limb, body);
        }
    }

    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<BandagedLimbComponent> ent, ref DamageChangedEvent args)
    {
        if (_net.IsClient || args.DamageDelta is not { } delta)
            return;

        var torn = 0f;
        foreach (var type in TearingDamage)
        {
            if (delta.DamageDict.TryGetValue(type, out var amount) && amount > 0)
                torn += amount.Float();
        }

        if (torn > 0f)
            Soak(ent, torn * TearMultiplier);
    }

    public bool CanBandage(EntityUid item, EntityUid target)
    {
        return HasComp<BandageComponent>(item)
            && TryComp<BodyComponent>(target, out var body)
            && body.BodyType == BodyType.Complex;
    }

    public bool TryFindLimb(EntityUid user, EntityUid target, [NotNullWhen(true)] out Entity<BodyPartComponent>? limb)
    {
        limb = null;
        var aimed = TryComp<TargetingComponent>(user, out var targeting)
            ? _body.ConvertTargetBodyPart(targeting.Target)
            : (BodyPartType.Other, BodyPartSymmetry.None);

        var constantBleed = TryComp<BloodstreamComponent>(target, out var bloodstream)
            ? bloodstream.BleedAmountNotFromWounds
            : 0f;

        var worst = 0f;
        foreach (var (uid, part) in _body.GetBodyChildren(target))
        {
            if (TryComp<BandagedLimbComponent>(uid, out var bandaged) && !bandaged.Bloody)
                continue;

            var bleeding = GetBleeding(uid);
            if (part.PartType == BodyPartType.Chest)
                bleeding += constantBleed;

            if (bleeding <= 0f)
                continue;

            if ((part.PartType, part.Symmetry) == aimed)
            {
                limb = (uid, part);
                return true;
            }

            if (bleeding <= worst)
                continue;

            worst = bleeding;
            limb = (uid, part);
        }

        return limb != null;
    }

    public void ApplyBandage(EntityUid target, ref HealingDoAfterEvent args)
    {
        if (args.Used is not { } used
            || !TryComp<BandageComponent>(used, out var bandage)
            || !TryComp<HealingComponent>(used, out var healing)
            || !TryFindLimb(args.User, target, out var limb))
            return;

        var bandaged = EnsureComp<BandagedLimbComponent>(limb.Value);
        bandaged.BleedReduction = bandage.BleedReduction;
        bandaged.MaxAbsorbency = bandage.Absorbency;
        bandaged.Absorbency = bandage.Absorbency;
        bandaged.Bloody = false;
        Dirty(limb.Value, bandaged);

        _wound.TryHealBleedingWounds(limb.Value, -GetBleeding(limb.Value) * bandage.InstantReduction, out _);
        if (TryComp<BloodstreamComponent>(target, out var bloodstream))
            _bloodstream.ReduceConstantBleed((target, bloodstream), -healing.BloodlossModifier);

        var ev = new LimbDressingChangedEvent(target);
        RaiseLocalEvent(ref ev);

        _popup.PopupClient(
            Loc.GetString("bandage-applied", ("part", PartName(limb.Value.Comp))),
            target,
            args.User);
        _audio.PlayPredicted(healing.HealingEndSound, target, args.User);
        _adminLogger.Add(LogType.Healed,
            $"{ToPrettyString(args.User):user} bandaged {ToPrettyString(limb.Value):part} of {ToPrettyString(target):target}");

        var usedUp = true;
        if (TryComp<StackComponent>(used, out var stack))
        {
            _stack.ReduceCount((used, stack), 1);
            usedUp = _stack.GetCount((used, stack)) <= 0;
        }
        else
        {
            PredictedQueueDel(used);
        }

        args.Repeat = !usedUp && TryFindLimb(args.User, target, out _);
        args.Handled = true;
    }

    private void UpdateLimb(Entity<BandagedLimbComponent> limb, EntityUid? body)
    {
        if (TerminatingOrDeleted(limb))
            return;

        if (body == null)
        {
            RemComp<BandagedLimbComponent>(limb);
            return;
        }

        var bleeding = GetBleeding(limb);
        if (bleeding <= 0f)
        {
            if (!HasOpenWounds(limb))
                RemoveBandage(limb, body.Value);

            return;
        }

        var seconds = (float) UpdateInterval.TotalSeconds;
        _wound.TryHealBleedingWounds(limb, -limb.Comp.BleedReduction * seconds, out _);
        Soak(limb, bleeding * seconds);
    }

    private void Soak(Entity<BandagedLimbComponent> limb, float amount)
    {
        if (!TryComp<BodyPartComponent>(limb, out var part) || part.Body is not { } body)
            return;

        limb.Comp.Absorbency -= amount;
        if (limb.Comp.Absorbency <= 0f)
        {
            _popup.PopupEntity(
                Loc.GetString("bandage-soaked-through",
                    ("target", Identity.Entity(body, EntityManager)),
                    ("part", PartName(part))),
                body,
                PopupType.MediumCaution);
            RemoveBandage(limb, body);
            return;
        }

        if (limb.Comp.Bloody || limb.Comp.Absorbency > limb.Comp.MaxAbsorbency * BloodyFraction)
            return;

        limb.Comp.Bloody = true;
        Dirty(limb);

        var ev = new LimbDressingChangedEvent(body);
        RaiseLocalEvent(ref ev);
    }

    private void RemoveBandage(EntityUid limb, EntityUid body)
    {
        RemComp<BandagedLimbComponent>(limb);

        var ev = new LimbDressingChangedEvent(body);
        RaiseLocalEvent(ref ev);
    }

    private float GetBleeding(EntityUid limb)
    {
        var total = 0f;
        foreach (var wound in _wound.GetWoundableWounds(limb))
        {
            if (TryComp<BleedInflicterComponent>(wound, out var bleeds) && bleeds.IsBleeding)
                total += bleeds.BleedingAmount.Float();
        }

        return total;
    }

    private bool HasOpenWounds(EntityUid limb)
    {
        foreach (var wound in _wound.GetWoundableWounds(limb))
        {
            if (!wound.Comp.IsScar)
                return true;
        }

        return false;
    }

    private string PartName(BodyPartComponent part)
    {
        return Loc.GetString("injury-part",
            ("symmetry", part.Symmetry.ToString()),
            ("type", part.PartType.ToString().ToLowerInvariant()));
    }
}
