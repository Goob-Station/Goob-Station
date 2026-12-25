using Content.Goobstation.Shared.Cooking.Components;
using Content.Server.Temperature.Systems;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Temperature.Components;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Cooking;

public sealed partial class FoodChillSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private TemperatureSystem _temperature = default!;

    [Dependency] private EntityQuery<FoodBuffComponent> _buffQuery;
    [Dependency] private EntityQuery<TemperatureComponent> _temperatureQuery;

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + Interval;
        var query = EntityQueryEnumerator<FoodChillStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out var uid, out var chill, out var effect))
        {
            if (effect.AppliedTo is not { } target || !_temperatureQuery.TryComp(target, out var temperature))
                continue;

            var strength = _buffQuery.TryComp(uid, out var buff) ? buff.Strength : 1;
            var floor = chill.MinTemperatureBase - chill.MinTemperaturePerLevel * strength;
            if (temperature.CurrentTemperature <= floor)
                continue;

            var cooled = MathF.Max(floor, temperature.CurrentTemperature - chill.CoolingPerLevel * strength * (float) Interval.TotalSeconds);
            _temperature.ForceChangeTemperature(target, cooled, temperature);
        }
    }
}
