using System.Diagnostics.CodeAnalysis;
using Content.Shared._Shitmed.Medical.Surgery.Consciousness.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Pain;
using Content.Shared._Shitmed.Medical.Surgery.Pain.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body.Part;
using Content.Shared.FixedPoint;

namespace Content.Goobstation.Server.Medical.Injuries;

public sealed partial class InjurySystem : EntitySystem
{
    [Dependency] private ConsciousnessSystem _consciousness = default!;
    [Dependency] private PainSystem _pain = default!;

    private const string PainIdentifier = "Injury";
    private static readonly TimeSpan PainTime = TimeSpan.FromSeconds(20);

    public bool TryGetPart(TraumaComponent trauma, [NotNullWhen(true)] out Entity<BodyPartComponent>? part, out EntityUid body)
    {
        part = null;
        body = default;
        if (!TryComp<BodyPartComponent>(trauma.HoldingWoundable, out var partComp) || partComp.Body is not { } owner)
            return false;

        part = (trauma.HoldingWoundable.Value, partComp);
        body = owner;
        return true;
    }

    public void CausePain(EntityUid body, EntityUid part, float amount)
    {
        if (amount <= 0f || !_consciousness.TryGetNerveSystem(body, out var nerves))
            return;

        var pain = FixedPoint2.New(amount);
        if (!_pain.TryChangePainModifier(nerves.Value.Owner, part, PainIdentifier, pain, nerves.Value.Comp, PainTime))
            _pain.TryAddPainModifier(nerves.Value.Owner, part, PainIdentifier, pain, PainDamageTypes.WoundPain, nerves.Value.Comp, PainTime);
    }
}
