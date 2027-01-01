using Content.Goobstation.Shared.Medical.PatientCare;
using Robust.Client.Graphics;

namespace Content.Goobstation.Client.Medical;

public sealed partial class PatientLineSystem : SharedPatientLineSystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlay.AddOverlay(new PatientLineOverlay(EntityManager));
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<PatientLineOverlay>();
    }
}
