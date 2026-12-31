using Robust.Shared.Serialization;

namespace Content.Goobstation.Common.StationGrade;

/// <summary>
/// Each department should have a max points of around 20 (if they have 20 they'll get 100%)
/// </summary>
public sealed class StationGradeSystem : EntitySystem
{
    private const float CargoPointDivider = 5000; // for each 5k in cash they make they get 1 point

    public static StationGrade GetStationGrade(StationGradeData data)
    {
        var grade = new StationGrade();

        grade.CargoGrade = GetCargoGrade(data.TotalMoneyMade);
        grade.SecurityGrade = GetSecGrade(data);
        grade.CivilianGrade = GetCivilianGrade(data.Puddles);

        return grade;
    }

    public static float GetCargoGrade(float money)
    {
        var result = money / CargoPointDivider;

        return MathF.Min(MathF.Round(result, 2), 20);
    }

    public static float GetCivilianGrade(int puddles)
    {
        switch (puddles)
        {
            case < 10:
                return 20;
            case < 50:
                return 15;
            case < 75:
                return 5;
            default:
                return 0;
        }
    }

    public static float GetSecGrade(StationGradeData data)
    {
        if (data.Antags == 0)
            return 20;

        return data.Antags * data.AntagsInCustody;
    }

    public static float GetFinalGrade(StationGrade grades)
    {
        return grades.CargoGrade + grades.CivilianGrade + grades.EngineeringGrade + grades.MedicalGrade +
               grades.ScienceGrade + grades.SecurityGrade;
    }

}

[Serializable, NetSerializable, DataDefinition]
public partial struct StationGradeData()
{
    // Medical

    [DataField]
    public int TotalPlayers;

    [DataField]
    public int DeadPlayers;

    // Engineering

    [DataField]
    public int TotalApcs;

    [DataField]
    public int PoweredApcs;

    // Research

    [DataField]
    public int ResearchPoints;

    [DataField]
    public int ResearchCasualties;

    // Civilian

    [DataField]
    public int Puddles;

    // Cargo

    [DataField]
    public float TotalMoneyMade;

    // Security

    [DataField]
    public int Antags;

    [DataField]
    public int AntagsInCustody;
}

[Serializable, NetSerializable, DataDefinition]
public partial struct StationGrade
{
    [DataField]
    public float SecurityGrade;

    [DataField]
    public float EngineeringGrade;

    [DataField]
    public float ScienceGrade;

    [DataField]
    public float CivilianGrade;

    [DataField]
    public float CargoGrade;

    [DataField]
    public float MedicalGrade;
}
