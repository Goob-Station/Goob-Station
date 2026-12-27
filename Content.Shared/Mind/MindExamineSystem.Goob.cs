using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Mind.Components;
using Content.Shared.Overlays;

namespace Content.Shared.Mind;

public sealed partial class MindExamineSystem
{
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;

    private static bool IsDeadState(MindState state)
    {
        return state is MindState.Dead or MindState.DeadSSD or MindState.Irrecoverable;
    }

    public bool HasMedHud(EntityUid examiner)
    {
        if (HasComp<ShowHealthIconsComponent>(examiner) || HasComp<ShowHealthBarsComponent>(examiner))
            return true;

        if (_inventory.TryGetContainerSlotEnumerator(examiner, out var slots, ~SlotFlags.POCKET))
        {
            while (slots.NextItem(out var item))
            {
                if (HasComp<ShowHealthIconsComponent>(item) || HasComp<ShowHealthBarsComponent>(item))
                    return true;
            }
        }

        foreach (var held in _hands.EnumerateHeld(examiner))
        {
            if (TryComp<ShowHealthIconsComponent>(held, out var icons) && icons.WorksInHands
                || TryComp<ShowHealthBarsComponent>(held, out var bars) && bars.WorksInHands)
                return true;
        }

        return false;
    }
}
