// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MarkingWhitelistTest
{
    [Test]
    public async Task MothsVoxAndArachnidsCanUseUnrestrictedHairMarkings()
    {
        await using var pair = await PoolManager.GetServerClient();
        var markingManager = pair.Server.ResolveDependency<MarkingManager>();
        var prototypeManager = pair.Server.ResolveDependency<IPrototypeManager>();

        var commonHair = markingManager.Markings["HumanHairAfro"];
        var commonFacialHair = markingManager.Markings["HumanFacialHairAbe"];

        Assert.Multiple(() =>
        {
            foreach (var species in new[] { "Moth", "Vox", "Arachnid" })
            {
                Assert.That(
                    markingManager.MarkingsByCategoryAndSpecies(MarkingCategories.Hair, species),
                    Does.ContainKey(commonHair.ID),
                    $"{species} should be able to use shared hair markings.");
                Assert.That(
                    markingManager.MarkingsByCategoryAndSpeciesAndSex(MarkingCategories.Hair, species, Sex.Unsexed),
                    Does.ContainKey(commonHair.ID),
                    $"{species} should be able to use shared hair markings in the sex-filtered picker.");
                Assert.That(
                    markingManager.CanBeApplied(species, Sex.Unsexed, commonHair.AsMarking(), prototypeManager),
                    Is.True,
                    $"{species} should be able to apply shared hair markings.");

                Assert.That(
                    markingManager.MarkingsByCategoryAndSpecies(MarkingCategories.FacialHair, species),
                    Does.Not.ContainKey(commonFacialHair.ID),
                    $"{species} should not gain unrestricted facial hair markings.");
                Assert.That(
                    markingManager.CanBeApplied(species, Sex.Unsexed, commonFacialHair.AsMarking(), prototypeManager),
                    Is.False,
                    $"{species} should not be able to apply unrestricted facial hair markings.");
            }
        });

        await pair.CleanReturnAsync();
    }
}
