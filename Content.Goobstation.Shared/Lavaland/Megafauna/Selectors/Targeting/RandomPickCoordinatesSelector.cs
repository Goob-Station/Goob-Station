using Content.Goobstation.Shared.Lavaland.Megafauna.Systems;

// ReSharper disable once CheckNamespace
namespace Content.Goobstation.Shared.Lavaland.Megafauna.Selectors;

public sealed partial class RandomPickCoordinatesSelector : MegafaunaSelector
{
    [DataField(required: true)]
    public float Radius;

    protected override float InvokeImplementation(MegafaunaCalculationBaseArgs args)
    {
        var system = args.EntityManager.System<MegafaunaSystem>();
        system.PickRandomPosition(args, Radius);

        return DelaySelector.Get(args);
    }
}
