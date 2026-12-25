using Content.Server.Cargo.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Stacks;
using Robust.Shared.Timing;

namespace Content.Server._Goobstation.Cargo;

public sealed class MarketSaturationSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PricingSystem _pricing = default!;
    [Dependency] private SharedStackSystem _stack = default!;

    public double GetSellPrice(EntityUid station, EntityUid uid, Dictionary<string, float> pending)
    {
        var market = EnsureComp<MarketSaturationComponent>(station);
        Recover(market);
        return _pricing.GetPrice(uid, scale: (ent, price) => Scale(market, ent, price, pending));
    }

    public void RecordSales(EntityUid station, Dictionary<string, float> pending)
    {
        var market = EnsureComp<MarketSaturationComponent>(station);
        Recover(market);

        foreach (var (id, units) in pending)
        {
            market.Sold.TryGetValue(id, out var sold);
            market.Sold[id] = sold + units;
        }
    }

    public float GetMultiplier(MarketSaturationComponent market, float sold)
    {
        return MathF.Max(market.MinMultiplier, MathF.Pow(market.PriceFalloff, sold));
    }

    private double Scale(MarketSaturationComponent market, EntityUid uid, double price, Dictionary<string, float> pending)
    {
        if (price <= 0 || HasComp<CashComponent>(uid) || Prototype(uid) is not { } proto)
            return price;

        market.Sold.TryGetValue(proto.ID, out var sold);
        pending.TryGetValue(proto.ID, out var queued);
        pending[proto.ID] = queued + GetUnits(uid);

        return price * GetMultiplier(market, sold + queued);
    }

    private float GetUnits(EntityUid uid)
    {
        if (!TryComp<StackComponent>(uid, out var stack))
            return 1f;

        return (float) stack.Count / Math.Max(1, _stack.GetMaxCount(stack));
    }

    private void Recover(MarketSaturationComponent market)
    {
        var now = _timing.CurTime;
        var elapsed = now - market.LastRecovery;
        market.LastRecovery = now;

        if (elapsed <= TimeSpan.Zero || market.Sold.Count == 0)
            return;

        var factor = MathF.Pow(0.5f, (float) (elapsed / market.RecoveryHalfLife));
        foreach (var id in new List<string>(market.Sold.Keys))
        {
            var remaining = market.Sold[id] * factor;
            if (remaining < 0.01f)
                market.Sold.Remove(id);
            else
                market.Sold[id] = remaining;
        }
    }
}
