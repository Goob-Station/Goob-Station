using Content.Goobstation.Common.StatusEffects;
using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared._Shitmed.DoAfter;
using Content.Shared.Alert;
using Content.Shared.Examine;
using Content.Shared.Movement.Systems;
using Content.Shared.Nutrition;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class FoodBuffSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private AlertsSystem _alerts = default!;

    [Dependency] private EntityQuery<FoodBuffComponent> _buffQuery;

    public static readonly EntProtoId DefaultBuff = "StatusEffectFoodHaste";
    public static readonly TimeSpan BuffDuration = TimeSpan.FromMinutes(5);
    public const int MaxStrength = 5;

    [SubscribeLocalEvent]
    private void OnIngested(Entity<FoodQualityComponent> ent, ref IngestedEvent args)
    {
        if (ent.Comp.Bitten)
            return;

        ent.Comp.Bitten = true;
        Dirty(ent);

        if (_net.IsClient || ent.Comp.Complexity <= 0)
            return;

        ApplyBuff(args.Target, ent.Comp.Buff ?? DefaultBuff, ent.Comp.Complexity);
    }

    public void ApplyBuff(EntityUid target, EntProtoId buff, int strength)
    {
        if (_status.TryEffectsWithComp<FoodBuffComponent>(target, out var existing))
        {
            foreach (var effect in existing)
            {
                if (MetaData(effect).EntityPrototype?.ID is { } id && id != buff.Id)
                    _status.TryRemoveStatusEffect(target, id);
            }
        }

        if (!_status.TrySetStatusEffectDuration(target, buff, out var applied, BuffDuration) || !_buffQuery.TryComp(applied, out var comp))
            return;

        comp.Strength = Math.Clamp(strength, 1, MaxStrength);
        Dirty(applied.Value, comp);
        _movement.RefreshMovementSpeedModifiers(target);

        if (TryComp<StatusEffectAlertComponent>(applied, out var alert)
            && ProtoMan.Resolve(alert.Alert, out var alertProto) && alertProto.SupportsSeverity
            && TryComp<StatusEffectComponent>(applied, out var effectComp))
        {
            _alerts.UpdateAlert(target, alert.Alert, (short) comp.Strength, alert.ShowDuration ? effectComp.EndEffectTime : null);
        }
    }

    [SubscribeLocalEvent]
    private void OnAlertSeverity(Entity<FoodBuffComponent> ent, ref GetStatusEffectAlertSeverityEvent args)
    {
        args.Severity = (short) ent.Comp.Strength;
    }

    [SubscribeLocalEvent]
    private void OnHasteSpeed(Entity<FoodHasteStatusEffectComponent> ent, ref StatusEffectRelayedEvent<RefreshMovementSpeedModifiersEvent> args)
    {
        var modifier = 1f + ent.Comp.SpeedPerLevel * GetStrength(ent);
        args.Args.ModifySpeed(modifier, modifier);
    }

    [SubscribeLocalEvent]
    private void OnHasteDoAfter(Entity<FoodHasteStatusEffectComponent> ent, ref StatusEffectRelayedEvent<GetDoAfterDelayMultiplierEvent> args)
    {
        args.Args.Multiplier *= MathF.Max(0.1f, 1f - ent.Comp.ActionSpeedPerLevel * GetStrength(ent));
    }

    [SubscribeLocalEvent]
    private void OnHasteRemoved(Entity<FoodHasteStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        _movement.RefreshMovementSpeedModifiers(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<FoodQualityComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || ent.Comp.Complexity <= 0)
            return;

        var key = ent.Comp.Bitten ? "food-quality-examine-bitten" : "food-quality-examine";
        args.PushMarkup(Loc.GetString(key, ("quality", Math.Clamp(ent.Comp.Complexity, 1, MaxStrength))));
    }

    private int GetStrength(EntityUid effect)
    {
        return _buffQuery.TryComp(effect, out var comp) ? comp.Strength : 1;
    }
}
