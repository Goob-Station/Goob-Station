using Robust.Shared.Serialization;

namespace Content.Goobstation.Common.StationGrade;

/// <summary>
/// Each department should have a max points of around 20 (if they have 20 they'll get 100%)
/// </summary>
public sealed class StationGradeSystem : EntitySystem
{
    private const float CargoMoneyPerPoint = 5000; // for each 5k in cash they make they get 1 point
    private const float SciPointsPerPoint = 2000;

    public static StationGrade GetStationGrade(StationGradeData data)
    {
        var grade = new StationGrade();

        grade.CargoGrade = GetCargoGrade(data);
        grade.SecurityGrade = GetSecGrade(data);
        grade.CivilianGrade = GetCivilianGrade(data);
        grade.ScienceGrade = GetSciGrade(data);
        grade.EngineeringGrade = GetEngiGrade(data);

        return grade;
    }

    public static float GetCargoGrade(StationGradeData data)
    {
        var result = data.TotalMoneyMade / CargoMoneyPerPoint;

        return MathF.Min(MathF.Round(result, 2), 25);
    }

    public static float GetCivilianGrade(StationGradeData data)
    {
        switch (data.Puddles)
        {
            case < 10:
                return 20;
            case < 100:
                return 15;
            case < 150:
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

    public static float GetMedGrade(StationGradeData data)
    {
        if (data.TotalPlayers == 0 || data.AlivePlayers == 0)
            return 0;

        return data.TotalPlayers / data.AlivePlayers * 20;
    }

    public static float GetEngiGrade(StationGradeData data)
    {
        if (data.TotalApcs == 0 || data.PoweredApcs == 0)
            return 0;

        return data.TotalApcs / data.PoweredApcs * 20;
    }

    public static float GetSciGrade(StationGradeData data)
    {
        return MathF.Round(data.ResearchPoints / SciPointsPerPoint, 2);
    }

    public static float GetFinalGrade(StationGrade grades)
    {
        return MathF.Round(grades.CargoGrade + grades.CivilianGrade + grades.EngineeringGrade + grades.MedicalGrade +
                           grades.ScienceGrade + grades.SecurityGrade, 2);
    }

    public static string GetGradeWord(float score)
    {
        if (score > 100)
            return Robust.Shared.Localization.Loc.GetString("station-grade-100");
        if (score < 0)
            return Robust.Shared.Localization.Loc.GetString("station-grade-0");

        var rounded = Math.Round(score / 5.0) * 5;

        return Robust.Shared.Localization.Loc.GetString($"station-grade-{rounded}");
    }

}

[Serializable, NetSerializable, DataDefinition]
public partial struct StationGradeData()
{
    // Medical

    [DataField]
    public int TotalPlayers;

    [DataField]
    public int AlivePlayers;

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
