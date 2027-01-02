using Content.Goobstation.Shared.Contamination;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared._Shitmed.Medical.HealthAnalyzer;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared.Body.Systems;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client.HealthAnalyzer.UI;

public sealed partial class HealthAnalyzerWindow
{
    private void SetupScanDetail(bool advanced)
    {
        BloodLabelHeading.Visible = advanced;
        BloodLabel.Visible = advanced;
        ChemicalsButton.Disabled = !advanced;
        ChemicalsButton.ToolTip = advanced ? null : Loc.GetString("health-analyzer-needs-advanced");
    }

    private void DrawRoughOrganDiagnostics(EntityUid organ, string name, OrganSeverity severity)
    {
        var text = Loc.GetString("group-organ-status-rough",
            ("organ", name),
            ("severity", severity.ToString()));

        var container = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        container.AddChild(CreateDiagnosticGroupTitle(text, organ));
        GroupsContainer.AddChild(container);
    }

    private void AddVitalConditions(EntityUid target, HealthAnalyzerBodyMessage msg)
    {
        if (msg.Abnormal)
            AddCondition(Loc.GetString("condition-body-abnormal"));

        if (!msg.Advanced)
            return;

        var name = Identity.Name(target, _entityManager);
        if (_entityManager.TryGetComponent<HeartRateComponent>(target, out var heart))
        {
            AddCondition(Loc.GetString($"condition-body-heart-{heart.Rhythm.ToString().ToLowerInvariant()}",
                ("entity", name),
                ("rate", heart.Rate)));
        }

        if (_entityManager.TryGetComponent<BrainOxygenComponent>(target, out var brain)
            && _entityManager.TryGetComponent<MobStateComponent>(target, out var state)
            && state.CurrentState != MobState.Dead)
        {
            AddCondition(Loc.GetString("condition-body-brain-oxygen",
                ("entity", name),
                ("level", (int) MathF.Round(brain.Level * 100f))));
        }
    }

    private void AddCondition(string text)
    {
        ConditionsListContainer.AddChild(new RichTextLabel
        {
            Text = text,
            Margin = new Thickness(0, 4),
        });
    }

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
