using Content.Goobstation.Server.MassMedia;
using Content.Goobstation.Shared.PAI;
using Content.Server.CrewManifest;
using Content.Server.Medical;
using Content.Server.Medical.Components;
using Content.Server.Station.Systems;
using Content.Server.Store.Systems;
using Content.Shared.Actions.Components;
using Content.Shared.Body.Components;
using Content.Shared.CCVar;
using Content.Shared.MedicalScanner;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Player;

namespace Content.Goobstation.Server.PAI;

public sealed partial class PaiProjectorSystem
{
    [Dependency] private CrewManifestSystem _crewManifest = default!;
    [Dependency] private HealthAnalyzerSystem _healthAnalyzer = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private SharedPointLightSystem _light = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private StoreSystem _store = default!;

    private const string HostScannerContainer = "pai-host-scanner";

    [SubscribeLocalEvent]
    private void OnCardManifest(Entity<PaiProjectorComponent> ent, ref PaiOpenManifestActionEvent args)
    {
        OpenManifest(ent, args.Performer);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnHologramManifest(Entity<PaiHologramComponent> ent, ref PaiOpenManifestActionEvent args)
    {
        if (!TryGetProjector(ent, out var projector))
            return;

        OpenManifest(projector, args.Performer);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnCardHostScan(Entity<PaiProjectorComponent> ent, ref PaiHostScanActionEvent args)
    {
        ScanHost(ent, args.Performer);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnHologramHostScan(Entity<PaiHologramComponent> ent, ref PaiHostScanActionEvent args)
    {
        if (!TryGetProjector(ent, out var projector))
            return;

        ScanHost(projector, args.Performer);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnCardToggleLight(Entity<PaiProjectorComponent> ent, ref PaiToggleLightActionEvent args)
    {
        ToggleLight(ent, args.Action);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnHologramToggleLight(Entity<PaiHologramComponent> ent, ref PaiToggleLightActionEvent args)
    {
        if (!TryGetProjector(ent, out var projector))
            return;

        ToggleLight(projector, args.Action);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnNewsNotification(Entity<PaiProjectorComponent> ent, ref NewsReaderNotificationEvent args)
    {
        var body = ent.Comp.Hologram ?? ent.Owner;
        _popup.PopupEntity(Loc.GetString("pai-news-notification", ("title", args.Title)), body, body);
    }

    [SubscribeLocalEvent]
    private void OnHostScannerClosed(Entity<PaiHostScannerComponent> ent, ref BoundUIClosedEvent args)
    {
        if (TerminatingOrDeleted(ent)
            || !TryComp<HealthAnalyzerComponent>(ent, out var analyzer)
            || analyzer.ScannedEntity is not { } patient)
            return;

        _healthAnalyzer.StopAnalyzingEntity((ent.Owner, analyzer), patient);
    }

    private void OpenManifest(Entity<PaiProjectorComponent> ent, EntityUid user)
    {
        if (!TryComp<ActorComponent>(user, out var actor))
            return;

        if (!_config.GetCVar(CCVars.CrewManifestUnsecure) || _station.GetOwningStation(ent.Owner) is not { } station)
        {
            _popup.PopupEntity(Loc.GetString("pai-manifest-unavailable"), user, user);
            return;
        }

        _crewManifest.OpenEui(station, actor.PlayerSession);
    }

    private void ScanHost(Entity<PaiProjectorComponent> ent, EntityUid user)
    {
        if (GetHost(ent) is not { } host)
        {
            _popup.PopupEntity(Loc.GetString("pai-host-scan-no-host"), user, user);
            return;
        }

        if (ent.Comp.HostScanner is not { } scanner || !TryComp<HealthAnalyzerComponent>(scanner, out var analyzer))
        {
            EnsureHostScanner(ent);
            return;
        }

        _ui.OpenUi(scanner, HealthAnalyzerUiKey.Key, user);
        _healthAnalyzer.BeginAnalyzingEntity((scanner, analyzer), host);
    }

    private void EnsureHostScanner(Entity<PaiProjectorComponent> ent)
    {
        if (ent.Comp.HostScanner is { } scanner && !TerminatingOrDeleted(scanner))
            return;

        _container.EnsureContainer<ContainerSlot>(ent, HostScannerContainer);
        ent.Comp.HostScanner = SpawnInContainerOrDrop(ent.Comp.HostScannerPrototype, ent, HostScannerContainer);
    }

    private EntityUid? GetHost(EntityUid card)
    {
        var current = card;
        while (_container.TryGetContainingContainer((current, null, null), out var container))
        {
            current = container.Owner;
            if (HasComp<BodyComponent>(current))
                return current;
        }

        return null;
    }

    private void ToggleLight(Entity<PaiProjectorComponent> ent, Entity<ActionComponent> action)
    {
        ent.Comp.LightOn = !ent.Comp.LightOn;
        _actions.SetToggled(action.AsNullable(), ent.Comp.LightOn);
        UpdateLight(ent);
    }

    private void UpdateLight(Entity<PaiProjectorComponent> ent)
    {
        SetLight(ent, ent, ent.Comp.LightOn && ent.Comp.Hologram == null);

        if (ent.Comp.Hologram is { } hologram)
            SetLight(ent, hologram, ent.Comp.LightOn);
    }

    private void SetLight(Entity<PaiProjectorComponent> ent, EntityUid body, bool enabled)
    {
        if (TerminatingOrDeleted(body) || !enabled && !_light.TryGetLight(body, out _))
            return;

        var light = _light.EnsureLight(body);
        _light.SetColor(body, ent.Comp.ProjectionColor, light);
        _light.SetRadius(body, ent.Comp.LightRadius, light);
        _light.SetEnergy(body, ent.Comp.LightEnergy, light);
        _light.SetEnabled(body, enabled, light);
    }

    private void ResetSoftware(Entity<PaiProjectorComponent> ent)
    {
        if (TerminatingOrDeleted(ent))
            return;

        _ui.CloseUserUis(ent.Owner);
        _store.ResetPurchases(ent.Owner);

        ent.Comp.LightOn = false;
        UpdateLight(ent);

        if (TryComp<NewsReaderComponent>(ent, out var reader))
            reader.NotificationOn = false;
    }
}
