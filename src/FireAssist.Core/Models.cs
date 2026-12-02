namespace FireAssist.Core;

/// <summary>危险等级(GB 50140 第3.2节)</summary>
public enum HazardLevel
{
    Light = 0,      // 轻危险级
    Medium = 1,     // 中危险级
    Serious = 2     // 严重危险级
}

/// <summary>火灾种类(GB/T 4968):A固体 B液体 C气体 D金属 E带电 F烹饪油</summary>
[Flags]
public enum FireClass
{
    None = 0,
    A = 1,
    B = 2,
    C = 4,
    D = 8,
    E = 16,
    F = 32
}

/// <summary>楼层平面中的一个计算单元(房间/区域)</summary>
public record RoomUnit
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    /// <summary>用途关键词,如 office / electrical_room / kitchen / garage / archive</summary>
    public required string Usage { get; init; }
    /// <summary>平面左下角坐标与尺寸(米),矩形近似</summary>
    public double X { get; init; }
    public double Y { get; init; }
    public double W { get; init; }
    public double H { get; init; }
    public double Area => Math.Round(W * H, 1);
    /// <summary>是否设有室内消火栓</summary>
    public bool HasHydrant { get; init; }
    /// <summary>是否设有自动灭火系统</summary>
    public bool HasSuppression { get; init; }
}

public record FloorPlan
{
    public required string Building { get; init; }
    public required string Floor { get; init; }
    public required List<RoomUnit> Units { get; init; }
}

/// <summary>场所判定结果</summary>
public record ClassificationResult
{
    public required string UnitId { get; init; }
    public HazardLevel Hazard { get; init; }
    public FireClass FireClasses { get; init; }
    public required string Rationale { get; init; }
}

/// <summary>灭火级别计算结果</summary>
public record ComputeResult
{
    public required string UnitId { get; init; }
    public double Area { get; init; }
    public HazardLevel Hazard { get; init; }
    public FireClass FireClasses { get; init; }
    /// <summary>修正系数 K</summary>
    public double K { get; init; }
    /// <summary>单位灭火级别最大保护面积 U (m²/A 或 m²/B)</summary>
    public double U { get; init; }
    /// <summary>计算单元最小需配灭火级别 Q = K·S/U</summary>
    public double Q { get; init; }
    /// <summary>灭火级别单位("A" 或 "B")</summary>
    public required string LevelUnit { get; init; }
    /// <summary>单具灭火器最低配置灭火级别</summary>
    public double MinSingleLevel { get; init; }
    /// <summary>手提式灭火器最大保护距离(米)</summary>
    public double MaxProtectDistance { get; init; }
    public required string Formula { get; init; }
}

/// <summary>灭火器型号(规格表)</summary>
public record ExtinguisherModel
{
    public required string Code { get; init; }        // 如 MF/ABC4
    public required string AgentType { get; init; }   // 干粉(ABC) / 二氧化碳 / 水型
    public double RatingA { get; init; }              // A 类灭火级别
    public double RatingB { get; init; }              // B/C 类灭火级别
    public required FireClass Applicable { get; init; }
}

/// <summary>一个配置点</summary>
public record LayoutPoint
{
    public double X { get; init; }
    public double Y { get; init; }
    public int Count { get; set; }                    // 具数,2~5
    public required string ModelCode { get; init; }
}

/// <summary>一个计算单元的布点结果</summary>
public record LayoutResult
{
    public required string UnitId { get; init; }
    public required List<LayoutPoint> Points { get; init; }
    public int TotalCount { get; init; }
    public double TotalLevel { get; init; }
    public required string LevelUnit { get; init; }
    public double MaxProtectDistance { get; init; }
    public bool CoverageOk { get; init; }
    public required string Note { get; init; }
}
