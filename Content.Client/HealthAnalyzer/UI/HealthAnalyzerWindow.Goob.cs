using Content.Goobstation.Shared.Contamination;
using Content.Shared.Body.Systems;
using Content.Shared.IdentityManagement;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client.HealthAnalyzer.UI;

public sealed partial class HealthAnalyzerWindow
{
    private void AddContaminationConditions(EntityUid target, EntityUid? selectedPart)
    {
        var body = _entityManager.System<SharedBodySystem>();
        var name = Identity.Name(target, _entityManager);

        if (_entityManager.TryGetComponent<SurgicalPrepComponent>(target, out var prep))
        {
            var left = prep.ExpiresAt - IoCManager.Resolve<IGameTiming>().CurTime;
            if (left > TimeSpan.Zero)
            {
                ConditionsListContainer.AddChild(new RichTextLabel
                {
                    Text = Loc.GetString("condition-body-surgical-prep",
                        ("entity", name),
                        ("time", $"{(int) left.TotalMinutes}:{left.Seconds:D2}")),
                    Margin = new Thickness(0, 4),
                });
            }
        }

        foreach (var (partUid, part, infection) in body.GetBodyChildrenWithComponent<SiteInfectionComponent>(target))
        {
            if (infection.Stage == SiteInfectionStage.Colonized || selectedPart != null && partUid != selectedPart)
                continue;

            var partName = Loc.GetString("site-infection-part",
                ("symmetry", part.Symmetry.ToString()),
                ("type", part.PartType.ToString().ToLowerInvariant()));

            ConditionsListContainer.AddChild(new RichTextLabel
            {
                Text = Loc.GetString($"condition-body-infection-{infection.Stage.ToString().ToLowerInvariant()}",
                    ("entity", name),
                    ("part", partName)),
                Margin = new Thickness(0, 4),
            });
        }
    }
}
