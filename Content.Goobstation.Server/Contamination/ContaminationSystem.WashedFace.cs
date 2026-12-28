namespace Content.Goobstation.Server.Contamination;

public sealed partial class ContaminationSystem
{
    public void WashFace(EntityUid mob, float fraction)
    {
        if (fraction < 1f || _inventory.TryGetSlotEntity(mob, "mask", out _))
            return;

        EnsureComp<WashedFaceComponent>(mob).ExpiresAt = _timing.CurTime + WashedDuration;
    }

    private bool HasWashedFace(EntityUid mob)
    {
        return TryComp<WashedFaceComponent>(mob, out var washed) && washed.ExpiresAt > _timing.CurTime;
    }
}
