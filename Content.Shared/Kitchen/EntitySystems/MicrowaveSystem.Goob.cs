using Content.Goobstation.Common.Kitchen;

namespace Content.Shared.Kitchen.EntitySystems;

public abstract partial class MicrowaveSystem
{
    private readonly Dictionary<EntityUid, EntityUid> _goobCooks = new();

    private void GoobRememberCook(EntityUid microwave, EntityUid? user)
    {
        if (_net.IsClient)
            return;

        if (user is { } cook)
            _goobCooks[microwave] = cook;
        else
            _goobCooks.Remove(microwave);
    }

    private void GoobRaiseCooked(EntityUid microwave, uint count)
    {
        if (_net.IsClient)
            return;

        if (!_goobCooks.Remove(microwave, out var cook) || count == 0 || TerminatingOrDeleted(cook))
            return;

        var ev = new FoodCookedEvent(microwave, (int) count);
        RaiseLocalEvent(cook, ref ev);
    }

    private void GoobRaiseMealSpawned(EntityUid meal, MicrowaveMealRecipePrototype recipe)
    {
        var ev = new MealSpawnedEvent(meal, recipe.Complexity, recipe.Buff);
        RaiseLocalEvent(ref ev);
    }
}
