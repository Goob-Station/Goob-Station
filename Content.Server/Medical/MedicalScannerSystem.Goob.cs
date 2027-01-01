using Content.Server.Audio;
using Content.Server.Medical.Components;
using static Content.Shared.MedicalScanner.SharedMedicalScannerComponent;

namespace Content.Server.Medical;

public sealed partial class MedicalScannerSystem
{
    [Dependency] private readonly AmbientSoundSystem _ambient = default!;

    private void UpdateAmbience(Entity<MedicalScannerComponent> ent)
    {
        var status = GetStatus(ent, ent.Comp);
        _ambient.SetAmbience(ent, status is not (MedicalScannerStatus.Open or MedicalScannerStatus.Off));
    }
}
