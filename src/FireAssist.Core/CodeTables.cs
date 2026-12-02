namespace FireAssist.Core;

/// <summary>
/// GB 50140-2005《建筑灭火器配置设计规范》核心数据表(节选)。
/// </summary>
public static class CodeTables
{
    /// <summary>A 类火灾场所单位灭火级别最大保护面积 U (m²/A),表 6.2.1</summary>
    public static double UnitAreaA(HazardLevel h) => h switch
    {
        HazardLevel.Serious => 50.0,
        HazardLevel.Medium => 75.0,
        _ => 100.0
    };

    /// <summary>B、C 类火灾场所单位灭火级别最大保护面积 U (m²/B),表 6.2.2</summary>
    public static double UnitAreaB(HazardLevel h) => h switch
    {
        HazardLevel.Serious => 0.5,
        HazardLevel.Medium => 1.0,
        _ => 1.5
    };

    /// <summary>修正系数 K,表 7.3.2</summary>
    public static double CorrectionK(bool hasHydrant, bool hasSuppression) => (hasHydrant, hasSuppression) switch
    {
        (true, true) => 0.5,
        (false, true) => 0.7,
        (true, false) => 0.9,
        _ => 1.0
    };

    /// <summary>单具灭火器最小配置灭火级别(A 类场所),表 6.2.1</summary>
    public static double MinSingleA(HazardLevel h) => h switch
    {
        HazardLevel.Serious => 3.0,
        HazardLevel.Medium => 2.0,
        _ => 1.0
    };

    /// <summary>单具灭火器最小配置灭火级别(B、C 类场所),表 6.2.2</summary>
    public static double MinSingleB(HazardLevel h) => h switch
    {
        HazardLevel.Serious => 89.0,
        HazardLevel.Medium => 55.0,
        _ => 21.0
    };

    /// <summary>A 类场所手提式灭火器最大保护距离(m),表 5.2.1</summary>
    public static double MaxDistanceA(HazardLevel h) => h switch
    {
        HazardLevel.Serious => 15.0,
        HazardLevel.Medium => 20.0,
        _ => 25.0
    };

    /// <summary>B、C 类场所手提式灭火器最大保护距离(m),表 5.2.2</summary>
    public static double MaxDistanceB(HazardLevel h) => h switch
    {
        HazardLevel.Serious => 9.0,
        HazardLevel.Medium => 12.0,
        _ => 15.0
    };

    /// <summary>每个设置点灭火器数量下限(规范要求一个计算单元不少于 2 具,本项目要求每个配置点 2~5 具)</summary>
    public const int MinPerPoint = 2;
    /// <summary>每个设置点灭火器数量上限(规范 6.1.2:不宜多于 5 具)</summary>
    public const int MaxPerPoint = 5;

    /// <summary>常用手提式灭火器规格表(灭火级别取自规范附录 A)</summary>
    public static readonly IReadOnlyList<ExtinguisherModel> Models = new List<ExtinguisherModel>
    {
        new() { Code = "MS/Q6",  AgentType = "水型(清水6L)",   RatingA = 1, RatingB = 0,   Applicable = FireClass.A },
        new() { Code = "MF/ABC3", AgentType = "ABC干粉(3kg)",  RatingA = 2, RatingB = 34,  Applicable = FireClass.A | FireClass.B | FireClass.C | FireClass.E },
        new() { Code = "MF/ABC4", AgentType = "ABC干粉(4kg)",  RatingA = 2, RatingB = 55,  Applicable = FireClass.A | FireClass.B | FireClass.C | FireClass.E },
        new() { Code = "MF/ABC5", AgentType = "ABC干粉(5kg)",  RatingA = 3, RatingB = 89,  Applicable = FireClass.A | FireClass.B | FireClass.C | FireClass.E },
        new() { Code = "MF/ABC8", AgentType = "ABC干粉(8kg)",  RatingA = 4, RatingB = 144, Applicable = FireClass.A | FireClass.B | FireClass.C | FireClass.E },
        new() { Code = "MT/7",   AgentType = "二氧化碳(7kg)",  RatingA = 0, RatingB = 55,  Applicable = FireClass.B | FireClass.C | FireClass.E },
    };
}
