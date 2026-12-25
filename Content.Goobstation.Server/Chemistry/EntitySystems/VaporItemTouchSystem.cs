using Content.Server.Chemistry.Components;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Item;
using Robust.Shared.Containers;

namespace Content.Goobstation.Server.Chemistry.EntitySystems;

public sealed partial class VaporItemTouchSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    private const float TouchRange = 0.4f;

    private readonly HashSet<Entity<ItemComponent>> _items = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<VaporComponent, SolutionContainerManagerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var vapor, out var manager, out var xform))
        {
            if (!vapor.Active
                || !_solutions.TryGetSolution((uid, manager), VaporComponent.SolutionName, out _, out var solution)
                || solution.Volume <= 0)
                continue;

            _items.Clear();
            _lookup.GetEntitiesInRange(xform.Coordinates, TouchRange, _items, LookupFlags.Dynamic | LookupFlags.Sundries);
            foreach (var item in _items)
            {
                if (_container.IsEntityInContainer(item) || !vapor.ReactedEntities.Add(item))
                    continue;

                var ev = new ReagentTouchedEvent(item, solution);
                RaiseLocalEvent(ref ev);
            }
        }
    }
}
