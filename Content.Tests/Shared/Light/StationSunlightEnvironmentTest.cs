// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Light;
using NUnit.Framework;
using Robust.Shared.Maths;

namespace Content.Tests.Shared.Light;

// Pin the fallback behavior for maps with authored ambient light and malformed console values.
[TestFixture]
public sealed class StationSunlightEnvironmentTest
{
    [TestCase(-1f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    public void AmbientFallsBackToMap(float value)
    {
        var authored = Color.Orange.WithAlpha(0.75f);
        Assert.That(StationSunlightSettings.ResolveAmbient(authored, value), Is.EqualTo(authored));
    }

    [Test]
    public void AmbientOverridesBrightnessAndPreservesAlpha()
    {
        var authored = Color.Blue.WithAlpha(0.75f);
        Assert.That(StationSunlightSettings.ResolveAmbient(authored, 4f), Is.EqualTo(Color.White.WithAlpha(0.75f)));
        Assert.That(StationSunlightSettings.ResolveAmbient(authored, 0f), Is.EqualTo(Color.Black.WithAlpha(0.75f)));
    }

    [TestCase(-1f, 0f)]
    [TestCase(0.4f, 0.4f)]
    [TestCase(5f, 1f)]
    [TestCase(float.NaN, 0f)]
    public void SkyAcceptsOnlyFiniteOpacity(float value, float alpha)
    {
        var expected = Color.FromHex("#6084B8").WithAlpha(alpha);
        Assert.That(StationSunlightSettings.ResolveSky("invalid", value), Is.EqualTo(expected));
    }
}
