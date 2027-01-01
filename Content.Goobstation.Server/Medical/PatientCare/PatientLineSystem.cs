using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Medical.PatientCare;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Foldable;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.PatientCare;

public sealed partial class PatientLineSystem : SharedPatientLineSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedJointSystem _joints = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StandingStateSystem _standing = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private const string HitchJoint = "patient-line-hitch";
    private const float MinHitchLength = 0.5f;
    private const float HitchSlack = 0.25f;
    private const int LowRate = 50;

    private readonly List<Entity<PatientLineComponent>> _lines = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _lines.Clear();
        var query = EntityQueryEnumerator<PatientLineComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Patient != null)
                _lines.Add((uid, comp));
        }

        foreach (var ent in _lines)
        {
            UpdateLine(ent);
        }
    }

    private void UpdateLine(Entity<PatientLineComponent> ent)
    {
        if (ent.Comp.Patient is not { } patient)
            return;

        if (TerminatingOrDeleted(patient)
            || _container.IsEntityInContainer(ent)
            || !_transform.InRange(Transform(ent).Coordinates, Transform(patient).Coordinates, ent.Comp.Range)
            || ent.Comp.RequiresBreathMask && !HasBreathMask(patient))
        {
            Disconnect(ent);
            _popup.PopupEntity(Loc.GetString("patient-line-lost"), ent, PopupType.MediumCaution);
            return;
        }

        UpdateHitch(ent, patient);

        var attachment = GetAttachment(ent, patient, ent.Comp.Attachment);
        if (attachment == ent.Comp.Attachment)
            return;

        ent.Comp.Attachment = attachment;
        Dirty(ent);
    }

    private bool HasBreathMask(EntityUid patient)
    {
        return TryComp<InternalsComponent>(patient, out var internals) && internals.BreathTools.Count > 0;
    }

    private PatientLineAttachment GetAttachment(
        PatientLineComponent line,
        EntityUid patient,
        PatientLineAttachment? current = null)
    {
        if (line.RequiresBreathMask)
            return PatientLineAttachment.Face;

        var left = false;
        var right = false;
        foreach (var (_, part) in _body.GetBodyChildrenOfType(patient, BodyPartType.Arm))
        {
            left |= part.Symmetry == BodyPartSymmetry.Left;
            right |= part.Symmetry == BodyPartSymmetry.Right;
        }

        if (left && right)
        {
            if (current is PatientLineAttachment.LeftArm or PatientLineAttachment.RightArm)
                return current.Value;

            return _random.Prob(0.5f) ? PatientLineAttachment.LeftArm : PatientLineAttachment.RightArm;
        }

        if (left)
            return PatientLineAttachment.LeftArm;

        return right ? PatientLineAttachment.RightArm : PatientLineAttachment.Chest;
    }

    private void UpdateHitch(Entity<PatientLineComponent> ent, EntityUid patient)
    {
        var bed = ent.Comp.CanHitch && !Transform(ent).Anchored ? GetRollerBed(patient) : null;
        if (bed == ent.Comp.Hitch)
            return;

        Unhitch(ent);
        if (bed is not { } target)
            return;

        var joint = _joints.CreateDistanceJoint(ent, target, id: HitchJoint, minimumDistance: MinHitchLength);
        joint.CollideConnected = false;
        joint.MinLength = 0f;
        joint.MaxLength = joint.Length + HitchSlack;
        joint.Stiffness = 0f;
        ent.Comp.Hitch = target;
    }

    private EntityUid? GetRollerBed(EntityUid patient)
    {
        return CompOrNull<BuckleComponent>(patient)?.BuckledTo is { } strap && HasComp<RollerBedMountComponent>(strap)
            ? strap
            : null;
    }

    private void Unhitch(Entity<PatientLineComponent> ent)
    {
        if (ent.Comp.Hitch == null)
            return;

        ent.Comp.Hitch = null;
        _joints.RemoveJoint(ent, HitchJoint);
    }

    protected override void Connect(Entity<PatientLineComponent> ent, EntityUid patient, EntityUid user)
    {
        if (ent.Comp.RequiresLyingDown && !_standing.IsDown(patient))
        {
            _popup.PopupEntity(
                Loc.GetString("patient-line-must-lie-down", ("target", Identity.Entity(patient, EntityManager))),
                ent,
                user);
            return;
        }

        if (ent.Comp.RequiresBreathMask && !HasBreathMask(patient))
        {
            _popup.PopupEntity(
                Loc.GetString("patient-line-needs-breath-mask", ("target", Identity.Entity(patient, EntityManager))),
                ent,
                user);
            return;
        }

        Disconnect(ent);
        ent.Comp.Patient = patient;
        ent.Comp.Attachment = GetAttachment(ent, patient);
        Dirty(ent);
        _appearance.SetData(ent, PatientLineVisuals.Connected, true);

        _popup.PopupEntity(
            Loc.GetString(ent.Comp.ConnectPopup, ("target", Identity.Entity(patient, EntityManager))),
            ent,
            user);

        UpdateHitch(ent, patient);

        var ev = new PatientConnectedEvent(patient);
        RaiseLocalEvent(ent, ref ev);
    }

    private void Disconnect(Entity<PatientLineComponent> ent)
    {
        if (ent.Comp.Patient is not { } patient)
            return;

        ent.Comp.Patient = null;
        var ev = new PatientDisconnectedEvent(patient);
        RaiseLocalEvent(ent, ref ev);

        if (TerminatingOrDeleted(ent))
            return;

        Unhitch(ent);
        Dirty(ent);
        _appearance.SetData(ent, PatientLineVisuals.Connected, false);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<PatientLineComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.Patient == null)
            return;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("patient-line-disconnect-verb"),
            Act = () => Disconnect(ent),
        });
    }

    [SubscribeLocalEvent]
    private void OnTerminating(Entity<PatientLineComponent> ent, ref EntityTerminatingEvent args)
    {
        Disconnect(ent);
    }

    [SubscribeLocalEvent]
    private void OnBedFolded(Entity<RollerBedMountComponent> ent, ref FoldedEvent args)
    {
        if (args.IsFolded)
            _slots.TryEject(ent, ent.Comp.MonitorSlot, null, out _);

        _slots.SetLock(ent, ent.Comp.MonitorSlot, args.IsFolded);
        if (!args.IsFolded)
            return;

        var query = EntityQueryEnumerator<PatientLineComponent>();
        while (query.MoveNext(out var uid, out var line))
        {
            if (line.Hitch == ent.Owner)
                Unhitch((uid, line));
        }
    }

    public PatientScreen GetScreen(EntityUid? patient)
    {
        if (patient is not { } uid || TerminatingOrDeleted(uid))
            return PatientScreen.Idle;

        if (_mobState.IsDead(uid))
            return PatientScreen.Dead;

        return _mobState.IsCritical(uid)
            || HasComp<CardiacArrestComponent>(uid)
            || TryComp<HeartRateComponent>(uid, out var heart) && (heart.Rhythm != HeartRhythm.Steady || heart.Rate < LowRate)
                ? PatientScreen.Critical
                : PatientScreen.Alive;
    }
}
