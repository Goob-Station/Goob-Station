// SPDX-License-Identifier: AGPL-3.0-or-later

// Share the projected light direction between panel power, console prediction and rendered shadows.
using System.Numerics;
using Content.Server.Power.Components;
using Content.Server.Solar.Components;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Light;
using Content.Shared.Light.Components;
using Content.Shared.Physics;
using Content.Shared.Tag;
using JetBrains.Annotations;
using Robust.Shared.Configuration;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Profiling;
using Robust.Shared.Random;

namespace Content.Server.Solar.EntitySystems
{
    /// <summary>
    ///     Responsible for maintaining the solar-panel sun angle and updating <see cref='SolarPanelComponent'/> coverage.
    /// </summary>
    [UsedImplicitly]
    internal sealed class PowerSolarSystem : EntitySystem
    {
        // Support existing wall variants while allowing doors and other opt-in structures to cast a shadow.
        private static readonly ProtoId<TagPrototype> WallTag = "Wall";

        [Dependency] private readonly ProfManager _prof = default!;
        [Dependency] private readonly IConfigurationManager _cfg = default!;
        [Dependency] private readonly IRobustRandom _robustRandom = default!;
        [Dependency] private readonly RayCastSystem _rayCast = default!;
        [Dependency] private readonly SharedTransformSystem _transformSystem = default!;
        [Dependency] private readonly TagSystem _tags = default!;

        /// <summary>
        /// Maximum panel angular velocity range - used to stop people rotating panels fast enough that the lag prevention becomes noticable
        /// </summary>
        public const float MaxPanelVelocityDegrees = 1f;

        /// <summary>
        /// The current sun angle.
        /// </summary>
        public Angle TowardsSun = Angle.Zero;

        // Use one world-space convention for the panel incidence calculation and the renderer.
        public Vector2 TowardsSunVector => TowardsSun.ToWorldVec();

        public Angle SunAngularVelocity { get; private set; }

        public QueryFilter SunlightFilter { get; private set; }

        /// <summary>
        /// The distance before the sun is considered to have been 'visible anyway'.
        /// This value, like the occlusion semantics, is borrowed from all the other SS13 stations with solars.
        /// </summary>
        public float SunOcclusionCheckDistance = 20;

        /// <summary>
        /// TODO: *Should be moved into the solar tracker when powernet allows for it.*
        /// The current target panel rotation.
        /// </summary>
        public Angle TargetPanelRotation = Angle.Zero;

        /// <summary>
        /// TODO: *Should be moved into the solar tracker when powernet allows for it.*
        /// The current target panel velocity.
        /// </summary>
        public Angle TargetPanelVelocity = Angle.Zero;

        /// <summary>
        /// TODO: *Should be moved into the solar tracker when powernet allows for it.*
        /// Last update of total panel power.
        /// </summary>
        public float TotalPanelPower = 0;

        /// <summary>
        /// Queue of panels to update each cycle.
        /// </summary>
        private readonly Queue<Entity<SolarPanelComponent>> _updateQueue = new();

        public override void Initialize()
        {
            SubscribeLocalEvent<SolarPanelComponent, MapInitEvent>(OnMapInit);
            SubscribeLocalEvent<RoundRestartCleanupEvent>(Reset);
            // Apply speed edits live while retaining the current solar angle.
            Subs.CVar(_cfg, CCVars.SunAngularSpeed, OnSunAngularSpeedChanged, true);
            // Ignore loose props so moving furniture cannot block station-wide sunlight or panel output.
            var blockers = GetEntityQuery<SunlightBlockerComponent>();
            var transforms = GetEntityQuery<TransformComponent>();
            SunlightFilter = new QueryFilter
            {
                MaskBits = (int) CollisionGroup.Opaque,
                IsIgnored = uid => !(blockers.HasComp(uid) || _tags.HasTag(uid, WallTag))
                                   || !transforms.Comp(uid).Anchored,
            };
            RandomizeSun();
        }

        // Keep the last valid speed if a console edit would otherwise corrupt the simulation angle.
        private void OnSunAngularSpeedChanged(float degreesPerSecond)
        {
            if (!float.IsFinite(degreesPerSecond))
            {
                Log.Warning("Ignoring a non-finite value for light.sun_angular_speed.");
                return;
            }

            SunAngularVelocity = Angle.FromDegrees(degreesPerSecond);
        }

        public void Reset(RoundRestartCleanupEvent ev)
        {
            RandomizeSun();
            TargetPanelRotation = Angle.Zero;
            TargetPanelVelocity = Angle.Zero;
            TotalPanelPower = 0;
        }

        private void RandomizeSun()
        {
            // The configured rotation speed persists across rounds.
            TowardsSun = Math.Tau * _robustRandom.NextDouble();
        }

        private void OnMapInit(EntityUid uid, SolarPanelComponent component, MapInitEvent args)
        {
            UpdateSupply(uid, component);
        }

        public override void Update(float frameTime)
        {
            TowardsSun += SunAngularVelocity * frameTime;
            TowardsSun = TowardsSun.Reduced();

            TargetPanelRotation += TargetPanelVelocity * frameTime;
            TargetPanelRotation = TargetPanelRotation.Reduced();

            if (_updateQueue.Count > 0)
            {
                var panel = _updateQueue.Dequeue();
                if (panel.Comp.Running)
                    UpdatePanelCoverage(panel);
            }
            else
            {
                TotalPanelPower = 0;

                var query = EntityQueryEnumerator<SolarPanelComponent, TransformComponent>();
                while (query.MoveNext(out var uid, out var panel, out var xform))
                {
                    TotalPanelPower += panel.MaxSupply * panel.Coverage;
                    _transformSystem.SetWorldRotation(xform, TargetPanelRotation);
                    _updateQueue.Enqueue((uid, panel));
                }
            }
        }

        private void UpdatePanelCoverage(Entity<SolarPanelComponent> panel)
        {
            // Measure the panel ray separately so benchmark comparisons distinguish power cost from rendering cost.
            using var profile = _prof.IsEnabled ? _prof.Group(StationSunlightLabProfile.PanelGroup) : (ProfManager.GroupGuard?) null;
            var entity = panel.Owner;
            var xform = Comp<TransformComponent>(entity);

            // Clamp rear-facing incidence to zero so panels only generate power on their illuminated side.
            var panelNormal = _transformSystem.GetWorldRotation(xform).ToWorldVec();
            var towardsSun = TowardsSunVector;
            var coverage = Math.Clamp(Vector2.Dot(panelNormal, towardsSun), 0f, 1f);

            // Skip occlusion work when the panel has no incident light or is not installed.
            if (coverage > 0 && xform.Anchored)
            {
                var ray = _rayCast.CastRayClosest(
                    xform.MapID,
                    _transformSystem.GetWorldPosition(xform),
                    towardsSun * SunOcclusionCheckDistance,
                    SunlightFilter);
                if (ray.Hit)
                    coverage = 0;
            }

            // Total coverage calculated; apply it to the panel.
            panel.Comp.Coverage = coverage;
            UpdateSupply(panel, panel);
        }

        public void UpdateSupply(
            EntityUid uid,
            SolarPanelComponent? solar = null,
            PowerSupplierComponent? supplier = null)
        {
            if (!Resolve(uid, ref solar, ref supplier, false))
                return;

            supplier.MaxSupply = (int) (solar.MaxSupply * solar.Coverage);
        }
    }
}
