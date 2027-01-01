using Content.Shared.Chemistry.Reagent;

namespace Content.Goobstation.Shared.Medical.Blood;

[Flags]
public enum BloodType : byte
{
    None = 0,
    A = 1 << 0,
    B = 1 << 1,
    Rhesus = 1 << 2,
}

public static class BloodTypes
{
    private const uint HashOffset = 2166136261;
    private const uint HashPrime = 16777619;

    private static readonly (BloodType Type, uint Weight)[] Weights =
    {
        (BloodType.Rhesus, 37),
        (BloodType.A | BloodType.Rhesus, 33),
        (BloodType.B | BloodType.Rhesus, 9),
        (BloodType.None, 8),
        (BloodType.A, 6),
        (BloodType.A | BloodType.B | BloodType.Rhesus, 4),
        (BloodType.B, 2),
        (BloodType.A | BloodType.B, 1),
    };

    public static BloodType FromData(List<ReagentData>? data)
    {
        if (data == null)
            return BloodType.None;

        foreach (var entry in data)
        {
            if (entry is DnaData dna)
                return FromDna(dna.DNA);
        }

        return BloodType.None;
    }

    public static BloodType FromDna(string dna)
    {
        if (dna.Length == 0 || dna == Loc.GetString("forensics-dna-unknown"))
            return BloodType.None;

        var hash = HashOffset;
        foreach (var letter in dna)
        {
            hash = unchecked((hash ^ letter) * HashPrime);
        }

        var total = 0u;
        foreach (var (_, weight) in Weights)
        {
            total += weight;
        }

        var roll = hash % total;
        foreach (var (type, weight) in Weights)
        {
            if (roll < weight)
                return type;

            roll -= weight;
        }

        return BloodType.None;
    }

    public static bool CanReceive(BloodType recipient, BloodType donor)
    {
        return (donor & ~recipient) == BloodType.None;
    }

    public static string GetName(BloodType type)
    {
        var group = (type & (BloodType.A | BloodType.B)) switch
        {
            BloodType.A => "A",
            BloodType.B => "B",
            BloodType.None => "O",
            _ => "AB",
        };

        return (type & BloodType.Rhesus) != 0 ? group + "+" : group + "-";
    }
}
