namespace FireAssist.Core;

/// <summary>
/// 灭火器选型:按火灾种类过滤可用类型(E 类禁用非绝缘的水型),
/// 并按危险等级要求的单具最小灭火级别选规格。
/// </summary>
public static class Selector
{
    public record SelectionResult(
        string UnitId,
        ExtinguisherModel Model,
        IReadOnlyList<string> ExcludedTypes,
        string Rationale);

    public static SelectionResult Select(string unitId, FireClass classes, HazardLevel hazard, bool useB)
    {
        var excluded = new List<string>();

        // E 类(带电)火灾:禁用装有金属喇叭喷筒的二氧化碳及非绝缘水型;水型一律排除
        bool hasE = (classes & FireClass.E) != 0;

        var candidates = CodeTables.Models.Where(m =>
        {
            if ((m.Applicable & classes & (FireClass.A | FireClass.B | FireClass.C | FireClass.E)) == 0)
                return false;
            if (hasE && m.AgentType.Contains("水型"))
            {
                excluded.Add($"{m.Code}({m.AgentType}):E 类带电火灾禁用水型灭火器");
                return false;
            }
            // 场所需要的每一类火灾都要能覆盖(简化:要求型号适用面包含场所主类)
            var need = classes & (FireClass.A | FireClass.B | FireClass.C | FireClass.E);
            if ((m.Applicable & need) != need)
            {
                excluded.Add($"{m.Code}({m.AgentType}):不能覆盖该场所全部火灾种类 {need}");
                return false;
            }
            return true;
        }).ToList();

        double minSingle = useB ? CodeTables.MinSingleB(hazard) : CodeTables.MinSingleA(hazard);

        // 选满足单具最小灭火级别的最小型号,降低成本
        var chosen = candidates
            .OrderBy(m => useB ? m.RatingB : m.RatingA)
            .FirstOrDefault(m => (useB ? m.RatingB : m.RatingA) >= minSingle)
            ?? candidates.OrderByDescending(m => useB ? m.RatingB : m.RatingA).FirstOrDefault()
            ?? throw new InvalidOperationException($"单元 {unitId}: 无可用灭火器型号");

        var rationale = $"火灾种类 {classes},{(hasE ? "含 E 类带电火灾,已排除水型;" : "")}"
                        + $"单具最小灭火级别要求 {minSingle}{(useB ? "B" : "A")},选用 {chosen.Code}({chosen.AgentType})";

        return new SelectionResult(unitId, chosen, excluded, rationale);
    }
}
