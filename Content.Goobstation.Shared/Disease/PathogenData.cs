using System.Linq;
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Disease;

[ImplicitDataDefinitionForInheritors, Serializable, NetSerializable]
public sealed partial class PathogenData : ReagentData
{
    [DataField]
    public HashSet<int> Genotypes = new();

    public override ReagentData Clone()
    {
        return new PathogenData { Genotypes = new HashSet<int>(Genotypes) };
    }

    public override bool Equals(ReagentData? other)
    {
        return other is PathogenData pathogen && Genotypes.SetEquals(pathogen.Genotypes);
    }

    public override int GetHashCode()
    {
        var hash = 0;
        foreach (var genotype in Genotypes.OrderBy(g => g))
        {
            hash = HashCode.Combine(hash, genotype);
        }

        return hash;
    }
}
