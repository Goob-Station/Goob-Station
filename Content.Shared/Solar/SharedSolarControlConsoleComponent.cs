// SPDX-License-Identifier: MIT

using Robust.Shared.Serialization;

namespace Content.Shared.Solar
{
    [Serializable, NetSerializable]
    public sealed class SolarControlConsoleBoundInterfaceState : BoundUserInterfaceState
    {
        /// <summary>
        /// The target rotation of the panels in radians.
        /// </summary>
        public Angle Rotation;

        /// <summary>
        /// Use radians per second so extrapolation matches the server simulation clock.
        /// </summary>
        public Angle AngularVelocity;

        /// <summary>
        /// The total amount of power the panels are supplying.
        /// </summary>
        public float OutputPower;

        /// <summary>
        /// The current sun angle.
        /// </summary>
        public Angle TowardsSun;

        /// <summary>
        /// The star's angular velocity in radians per second.
        /// </summary>
        public readonly Angle SunAngularVelocity;

        /// <summary>
        /// The simulation time at which the panel and star angles were sampled.
        /// </summary>
        public readonly TimeSpan SampleTime;

        public SolarControlConsoleBoundInterfaceState(Angle rotation, Angle velocity, float power,
            Angle towardsSun, Angle sunAngularVelocity, TimeSpan sampleTime)
        {
            Rotation = rotation;
            AngularVelocity = velocity;
            OutputPower = power;
            TowardsSun = towardsSun;
            SunAngularVelocity = sunAngularVelocity;
            SampleTime = sampleTime;
        }

        /// <summary>
        /// Extrapolates the sun's bearing for the console display, starting from the last server sample.
        /// </summary>
        public Angle SunAngleAt(TimeSpan time) =>
            (TowardsSun + SunAngularVelocity * Math.Max(0, (time - SampleTime).TotalSeconds)).Reduced().FlipPositive();
    }

    [Serializable, NetSerializable]
    public sealed class SolarControlConsoleAdjustMessage : BoundUserInterfaceMessage
    {
        /// <summary>
        /// New target rotation of the panels in radians.
        /// </summary>
        public Angle Rotation;

        /// <summary>
        /// New target velocity of the panels in radians/second.
        /// </summary>
        public Angle AngularVelocity;
    }

    [Serializable, NetSerializable]
    public enum SolarControlConsoleUiKey
    {
        Key
    }
}
