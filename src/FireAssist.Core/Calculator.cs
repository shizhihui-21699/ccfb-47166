namespace FireAssist.Core;

/// <summary>
/// 灭火级别计算:Q = K·S/U(GB 50140 第 7.3 节)。
/// B/C 类场所按 B 计算;E 类场所按 A 类方法(规范 6.2.4:E 类场所不低于 A 类要求)。
/// </summary>
public static class Calculator
{
    public static ComputeResult Compute(RoomUnit unit, ClassificationResult cls)
    {
        // E 类(带电)场所按 A 类方法计算;B/C 类主导的场所按 B 计算
        bool useB = (cls.FireClasses & (FireClass.B | FireClass.C)) != 0
                    && (cls.FireClasses & FireClass.E) == 0;

        double k = CodeTables.CorrectionK(unit.HasHydrant, unit.HasSuppression);
        double u = useB ? CodeTables.UnitAreaB(cls.Hazard) : CodeTables.UnitAreaA(cls.Hazard);
        double q = Math.Ceiling(k * unit.Area / u * 10) / 10; // 向上保留 1 位
        double minSingle = useB ? CodeTables.MinSingleB(cls.Hazard) : CodeTables.MinSingleA(cls.Hazard);
        double maxDist = useB ? CodeTables.MaxDistanceB(cls.Hazard) : CodeTables.MaxDistanceA(cls.Hazard);
        string levelUnit = useB ? "B" : "A";

        return new ComputeResult
        {
            UnitId = unit.Id,
            Area = unit.Area,
            Hazard = cls.Hazard,
            FireClasses = cls.FireClasses,
            K = k,
            U = u,
            Q = q,
            LevelUnit = levelUnit,
            MinSingleLevel = minSingle,
            MaxProtectDistance = maxDist,
            Formula = $"Q = K·S/U = {k}×{unit.Area}/{u} = {q}{levelUnit}"
        };
    }
}
