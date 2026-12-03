using Content.Goobstation.Common.Religion;
using Content.Goobstation.Shared.Lavaland.Movement;
using Content.Shared._Goobstation.Wizard;
using Content.Shared.Magic;

namespace Content.Goobstation.Shared.Wizard;

public sealed partial class TileToggleSpellSystem : EntitySystem
{
    [Dependency] private SharedMagicSystem _magic = default!;

    [SubscribeLocalEvent]
    private void OnTileToggle(TileToggleSpellEvent ev)
    {
        if (ev.Handled || !_magic.PassesSpellPrerequisites(ev.Action, ev.Performer)) return;

        var touchEv = new BeforeCastTouchSpellEvent(ev.Target);
        RaiseLocalEvent(ev.Target, touchEv, true);
        if (touchEv.Cancelled)
        {
            ev.Handled = true;
            return;
        }

        if (HasComp<HierophantBeatComponent>(ev.Target))
        {
            RemComp<HierophantBeatComponent>(ev.Target);
        }
        else
        {
            EnsureComp<HierophantBeatComponent>(ev.Target);
        }

        ev.Handled = true;
    }
}
