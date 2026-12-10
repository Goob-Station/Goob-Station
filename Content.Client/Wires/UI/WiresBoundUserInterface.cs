// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Silicons.StationAi;
using Content.Shared.Wires;
using Robust.Client.Player;
using Robust.Client.UserInterface;

namespace Content.Client.Wires.UI
{
    public sealed class WiresBoundUserInterface : BoundUserInterface
    {
        [Dependency] private IPlayerManager _player = default!; // Goob

        [ViewVariables]
        private WiresMenu? _menu;

        public WiresBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
        {
        }

        protected override void Open()
        {
            base.Open();
            _menu = this.CreateWindow<WiresMenu>();
            _menu.OnAction += PerformAction;
        }

        protected override void UpdateState(BoundUserInterfaceState state)
        {
            base.UpdateState(state);

            // <Goob>
            var wiresState = (WiresBoundUserInterfaceState) state;

            if (_player.LocalEntity is { } local && EntMan.HasComponent<StationAiHeldComponent>(local))
            {
                foreach (var wire in wiresState.WiresList)
                {
                    wire.IsCut |= wire.IsDigital;
                }
            }

            _menu?.Populate(wiresState);
            // </Goob>
        }

        public void PerformAction(int id, WiresAction action)
        {
            SendMessage(new WiresActionMessage(id, action));
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing)
                return;

            _menu?.Dispose();
        }
    }
}
