using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using Content.Server.Administration;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Administration;
using Content.Shared.Body.Components;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.FixedPoint;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._Shitmed.Medical.Trauma;

[AdminCommand(AdminFlags.Debug)]
public sealed partial class AddTraumaCommand : LocalizedEntityCommands
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private TraumaSystem _trauma = default!;

    private const float DefaultSeverity = 12f;

    public override string Command => "addtrauma";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 3 or > 4)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            shell.WriteLine(Help);
            return;
        }

        if (!TryGetTarget(args[0], out var target))
        {
            shell.WriteError(Loc.GetString("shell-invalid-entity-id"));
            return;
        }

        var name = EntityManager.ToPrettyString(target.Value).ToString();
        if (!TryGetLocation(target.Value, args[1], out var location))
        {
            shell.WriteError(Loc.GetString("cmd-addtrauma-bad-location",
                ("target", name),
                ("location", args[1]),
                ("valid", string.Join(", ", GetLocations(target.Value).Select(l => l.Name).Distinct()))));
            return;
        }

        var type = _proto.EnumeratePrototypes<TraumaTypePrototype>()
            .FirstOrDefault(p => p.ID.Equals(args[2], StringComparison.OrdinalIgnoreCase));
        if (type == null)
        {
            shell.WriteError(Loc.GetString("cmd-addtrauma-bad-trauma",
                ("trauma", args[2]),
                ("valid", string.Join(", ", GetTraumas(location)))));
            return;
        }

        if (!Fits(type, location))
        {
            shell.WriteError(Loc.GetString("cmd-addtrauma-wrong-location",
                ("trauma", type.ID),
                ("location", location.Name),
                ("valid", string.Join(", ", GetTraumas(location)))));
            return;
        }

        var severity = GetDefaultSeverity(type, location);
        if (args.Length == 4)
        {
            if (!float.TryParse(args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                || !float.IsFinite(parsed)
                || parsed <= 0f)
            {
                shell.WriteError(Loc.GetString("cmd-addtrauma-bad-severity", ("severity", args[3])));
                return;
            }

            severity = FixedPoint2.New(parsed);
        }

        if (!_trauma.TryInflictTrauma(location.Part, type.ID, severity, location.Organ?.Owner))
        {
            shell.WriteError(Loc.GetString("cmd-addtrauma-failure",
                ("target", name),
                ("trauma", type.ID),
                ("location", location.Name)));
            return;
        }

        shell.WriteLine(Loc.GetString("cmd-addtrauma-success",
            ("target", name),
            ("trauma", type.ID),
            ("location", location.Name),
            ("severity", severity.ToString())));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
        {
            return CompletionResult.FromHintOptions(
                CompletionHelper.Components<BodyComponent>(args[0], EntityManager),
                Loc.GetString("cmd-addtrauma-hint-target"));
        }

        if (args.Length is 0 or > 4 || !TryGetTarget(args[0], out var target))
            return CompletionResult.Empty;

        if (args.Length == 2)
        {
            var options = GetLocations(target.Value)
                .DistinctBy(l => l.Name)
                .Select(l => new CompletionOption(
                    l.Name,
                    Loc.GetString(l.Organ == null ? "cmd-addtrauma-hint-limb" : "cmd-addtrauma-hint-organ")));
            return CompletionResult.FromHintOptions(options, Loc.GetString("cmd-addtrauma-hint-location"));
        }

        if (!TryGetLocation(target.Value, args[1], out var location))
            return CompletionResult.Empty;

        if (args.Length == 3)
            return CompletionResult.FromHintOptions(GetTraumas(location), Loc.GetString("cmd-addtrauma-hint-trauma"));

        return _proto.TryIndex<TraumaTypePrototype>(args[2], out var type)
            ? CompletionResult.FromHint(Loc.GetString("cmd-addtrauma-hint-severity",
                ("default", GetDefaultSeverity(type, location).ToString())))
            : CompletionResult.Empty;
    }

    private bool TryGetTarget(string text, [NotNullWhen(true)] out EntityUid? target)
    {
        target = null;
        return NetEntity.TryParse(text, out var net)
            && EntityManager.TryGetEntity(net, out target)
            && EntityManager.HasComponent<BodyComponent>(target);
    }

    private List<TraumaLocation> GetLocations(EntityUid body)
    {
        var limbs = new List<TraumaLocation>();
        var organs = new List<TraumaLocation>();
        foreach (var (partUid, part) in _body.GetBodyChildren(body))
        {
            if (!EntityManager.TryGetComponent<WoundableComponent>(partUid, out var woundable))
                continue;

            var limb = part.Symmetry == BodyPartSymmetry.None
                ? part.PartType.ToString()
                : $"{part.Symmetry}{part.PartType}";
            limbs.Add(new TraumaLocation(limb, (partUid, woundable), null));

            foreach (var (organUid, organ) in _body.GetPartOrgans(partUid, part))
            {
                if (organ.SlotId != string.Empty)
                    organs.Add(new TraumaLocation(organ.SlotId, (partUid, woundable), (organUid, organ)));
            }
        }

        limbs.AddRange(organs);
        return limbs;
    }

    private bool TryGetLocation(EntityUid body, string name, out TraumaLocation location)
    {
        foreach (var option in GetLocations(body))
        {
            if (!option.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                continue;

            location = option;
            return true;
        }

        location = default;
        return false;
    }

    private IEnumerable<string> GetTraumas(TraumaLocation location)
    {
        return _proto.EnumeratePrototypes<TraumaTypePrototype>()
            .Where(p => Fits(p, location))
            .Select(p => p.ID)
            .Order();
    }

    private static bool Fits(TraumaTypePrototype type, TraumaLocation location)
    {
        return type.Target switch
        {
            TraumaTarget.Organ => location.Organ != null,
            TraumaTarget.Bone => location.Organ == null && GetBone(location) != null,
            TraumaTarget.ParentWoundable => location.Organ == null && location.Part.Comp.ParentWoundable != null,
            _ => location.Organ == null,
        };
    }

    private static EntityUid? GetBone(TraumaLocation location)
    {
        var bones = location.Part.Comp.Bone.ContainedEntities;
        return bones.Count > 0 ? bones[0] : null;
    }

    private FixedPoint2 GetDefaultSeverity(TraumaTypePrototype type, TraumaLocation location)
    {
        if (type.Target == TraumaTarget.Organ && location.Organ is { } organ)
            return organ.Comp.IntegrityCap / 2f;

        return type.Target == TraumaTarget.Bone && EntityManager.TryGetComponent<BoneComponent>(GetBone(location), out var bone)
            ? bone.IntegrityCap
            : FixedPoint2.New(DefaultSeverity);
    }

    private readonly record struct TraumaLocation(
        string Name,
        Entity<WoundableComponent> Part,
        Entity<OrganComponent>? Organ);
}
