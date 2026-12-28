// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Solar.Components;
using Content.Shared.Solar;
using JetBrains.Annotations;
using Robust.Server.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server.Solar.EntitySystems
{
    /// <summary>
    /// Responsible for updating solar control consoles.
    /// </summary>
    [UsedImplicitly]
    internal sealed class PowerSolarControlConsoleSystem : EntitySystem
    {
        [Dependency] private readonly PowerSolarSystem _powerSolarSystem = default!;
        [Dependency] private readonly UserInterfaceSystem _uiSystem = default!;
        // Stamp panel and sun angles in the simulation clock shared with the client.
        [Dependency] private readonly IGameTiming _timing = default!;

        /// <summary>
        /// Timer used to avoid updating the UI state every frame (which would be overkill)
        /// </summary>
        private float _updateTimer;
        // Track star speed changes so the slow console cadence can be bypassed after a live edit.
        private Angle _sentSunVelocity;

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<SolarControlConsoleComponent, SolarControlConsoleAdjustMessage>(OnUIMessage);
            // Sample the bearing after it advances for this tick so the caption and light geometry share an epoch.
            UpdatesAfter.Add(typeof(PowerSolarSystem));
        }

        public override void Update(float frameTime)
        {
            _updateTimer += frameTime;
            // Send angular-speed changes immediately so clients stop extrapolating with an obsolete velocity.
            var velocity = _powerSolarSystem.SunAngularVelocity;
            if (_updateTimer < 1f && _sentSunVelocity == velocity)
                return;

            _updateTimer = 0f;
            _sentSunVelocity = velocity;
            var state = new SolarControlConsoleBoundInterfaceState(
                _powerSolarSystem.TargetPanelRotation, _powerSolarSystem.TargetPanelVelocity,
                _powerSolarSystem.TotalPanelPower, _powerSolarSystem.TowardsSun, velocity, _timing.CurTime);
            var query = EntityQueryEnumerator<SolarControlConsoleComponent, UserInterfaceComponent>();
            while (query.MoveNext(out var uid, out _, out var uiComp))
                _uiSystem.SetUiState((uid, uiComp), SolarControlConsoleUiKey.Key, state);
        }

        private void OnUIMessage(EntityUid uid, SolarControlConsoleComponent component, SolarControlConsoleAdjustMessage msg)
        {
            if (double.IsFinite(msg.Rotation))
            {
                _powerSolarSystem.TargetPanelRotation = msg.Rotation.Reduced();
            }
            if (double.IsFinite(msg.AngularVelocity))
            {
                var degrees = msg.AngularVelocity.Degrees;
                degrees = Math.Clamp(degrees, -PowerSolarSystem.MaxPanelVelocityDegrees, PowerSolarSystem.MaxPanelVelocityDegrees);
                _powerSolarSystem.TargetPanelVelocity = Angle.FromDegrees(degrees);
            }
        }

    }
}
