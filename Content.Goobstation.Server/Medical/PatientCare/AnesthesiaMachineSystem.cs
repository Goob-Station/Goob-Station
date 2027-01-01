using Content.Goobstation.Shared.Medical.Heart;
using Content.Goobstation.Shared.Medical.PatientCare;
using Content.Shared._Shitmed.Surgery;
using Content.Shared.Examine;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.StatusEffectNew;
using Content.Shared.Verbs;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Medical.PatientCare;

public sealed partial class AnesthesiaMachineSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private static readonly EntProtoId Unconscious = "StatusEffectForcedSleeping";
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan SleepTime = TimeSpan.FromSeconds(3);

    private static readonly AnesthesiaDose[] Doses =
    {
        AnesthesiaDose.Light,
        AnesthesiaDose.Standard,
        AnesthesiaDose.Deep,
    };

    private const float InduceFraction = 0.06f;
    private const float MaxWakePerSecond = 0.03f;
    private const float AsleepDepth = 0.35f;
    private const float SlowHeartDepth = 0.6f;
    private const float SlowestHeartDepth = 1.2f;
    private const float NoBreathDepth = 1f;
    private const float MaxRateDrop = 20f;
    private const float PainWakes = 0.07f;

    private readonly List<Entity<AnesthetizedComponent>> _patients = new();
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        _patients.Clear();
        var query = EntityQueryEnumerator<AnesthetizedComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            _patients.Add((uid, comp));
        }

        foreach (var ent in _patients)
        {
            UpdatePatient(ent);
        }
    }

    private void UpdatePatient(Entity<AnesthetizedComponent> ent)
    {
        var connected = !TerminatingOrDeleted(ent.Comp.Machine)
            && TryComp<PatientLineComponent>(ent.Comp.Machine, out var line)
            && line.Patient == ent.Owner;

        var target = connected ? GetTargetDepth(ent.Comp.Machine) : 0f;
        var step = MathF.Max((target - ent.Comp.Depth) * InduceFraction, -MaxWakePerSecond);
        ent.Comp.Depth = MathF.Max(0f, ent.Comp.Depth + step);

        if (!connected && ent.Comp.Depth < 0.02f)
        {
            RemComp<AnesthetizedComponent>(ent);
            return;
        }

        if (ent.Comp.Depth >= AsleepDepth && !_mobState.IsDead(ent))
            _status.TryUpdateStatusEffectDuration(ent, Unconscious, SleepTime);
    }

    private float GetTargetDepth(EntityUid machine)
    {
        if (!_toggle.IsActivated(machine) || !TryComp<AnesthesiaMachineComponent>(machine, out var comp))
            return 0f;

        return comp.Dose switch
        {
            AnesthesiaDose.Light => 0.6f,
            AnesthesiaDose.Deep => 1.3f,
            _ => 0.9f,
        };
    }

    [SubscribeLocalEvent]
    private void OnConnected(Entity<AnesthesiaMachineComponent> ent, ref PatientConnectedEvent args)
    {
        EnsureComp<AnesthetizedComponent>(args.Patient).Machine = ent;
    }

    [SubscribeLocalEvent]
    private void OnBreathAttempt(Entity<AnesthetizedComponent> ent, ref BreathAttemptEvent args)
    {
        if (ent.Comp.Depth >= NoBreathDepth)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnGetHeartRate(Entity<AnesthetizedComponent> ent, ref GetHeartRateEvent args)
    {
        var depth = (ent.Comp.Depth - SlowHeartDepth) / (SlowestHeartDepth - SlowHeartDepth);
        args.Rate -= MaxRateDrop * Math.Clamp(depth, 0f, 1f);
    }

    [SubscribeLocalEvent]
    private void OnSurgeryPain(Entity<AnesthetizedComponent> ent, ref SurgeryPainEvent args)
    {
        ent.Comp.Depth = MathF.Max(0f, ent.Comp.Depth - PainWakes);
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<AnesthetizedComponent> ent, ref RejuvenateEvent args)
    {
        ent.Comp.Depth = 0f;
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<AnesthesiaMachineComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;
        foreach (var dose in Doses)
        {
            var name = Loc.GetString(GetDoseName(dose));
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("anesthesia-machine-verb-dose", ("dose", name)),
                Disabled = ent.Comp.Dose == dose,
                Act = () =>
                {
                    ent.Comp.Dose = dose;
                    _popup.PopupEntity(Loc.GetString("anesthesia-machine-set-dose", ("dose", name)), ent, user);
                },
            });
        }
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<AnesthesiaMachineComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("anesthesia-machine-examine", ("dose", Loc.GetString(GetDoseName(ent.Comp.Dose)))));
    }

    private static string GetDoseName(AnesthesiaDose dose)
    {
        return dose switch
        {
            AnesthesiaDose.Light => "anesthesia-dose-light",
            AnesthesiaDose.Deep => "anesthesia-dose-deep",
            _ => "anesthesia-dose-standard",
        };
    }
}
