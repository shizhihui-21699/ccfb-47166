namespace FireAssist.Core;

/// <summary>
/// 场所判定:根据用途关键词判定危险等级与火灾种类(GB 50140 附录 C/D 的简化规则表)。
/// 实际部署时此工具可由模型结合规范条文推理,这里给出确定性基线。
/// </summary>
public static class Classifier
{
    private record Rule(string[] Keywords, HazardLevel Hazard, FireClass Classes, string Basis);

    private static readonly List<Rule> Rules = new()
    {
        new(new[]{"electrical_room","配电","变电","发电机房","开关站"},
            HazardLevel.Medium, FireClass.E | FireClass.A,
            "配电/变电场所:存在带电设备,按 E 类(带电火灾)并兼顾 A 类固体可燃物,中危险级"),
        new(new[]{"datacenter","机房","计算机房","服务器"},
            HazardLevel.Serious, FireClass.E | FireClass.A,
            "电子计算机房等设备密集场所,规范附录列为严重危险级,E 类为主兼顾 A 类"),
        new(new[]{"kitchen","厨房","餐饮","食堂"},
            HazardLevel.Medium, FireClass.B | FireClass.F | FireClass.A,
            "厨房:食用油与燃气,按 B 类(兼 F 类烹饪油)与 A 类,中危险级"),
        new(new[]{"garage","车库","停车"},
            HazardLevel.Medium, FireClass.B | FireClass.A,
            "汽车库:燃油属 B 类,内饰固体属 A 类,中危险级"),
        new(new[]{"archive","档案","资料室","书库"},
            HazardLevel.Medium, FireClass.A,
            "档案/书库:大量固体可燃物,A 类,中危险级"),
        new(new[]{"warehouse","仓库","库房","堆场"},
            HazardLevel.Serious, FireClass.A,
            "可燃物仓库:火灾荷载大,A 类,严重危险级"),
        new(new[]{"lab","实验室","化验"},
            HazardLevel.Serious, FireClass.B | FireClass.C | FireClass.A,
            "实验室:易燃液体/气体,B、C 类兼 A 类,严重危险级"),
        new(new[]{"mall","商场","营业厅","超市","商铺"},
            HazardLevel.Medium, FireClass.A,
            "商场营业厅:A 类固体可燃物,中危险级"),
        new(new[]{"office","办公","会议","写字"},
            HazardLevel.Light, FireClass.A,
            "普通办公室:A 类固体可燃物,火灾荷载低,轻危险级"),
        new(new[]{"corridor","走廊","门厅","前室","大堂"},
            HazardLevel.Light, FireClass.A,
            "走道门厅:可燃物少,A 类,轻危险级"),
    };

    public static ClassificationResult Classify(RoomUnit unit)
    {
        var usage = unit.Usage.ToLowerInvariant();
        var rule = Rules.FirstOrDefault(r => r.Keywords.Any(k => usage.Contains(k)));
        if (rule is null)
        {
            return new ClassificationResult
            {
                UnitId = unit.Id,
                Hazard = HazardLevel.Light,
                FireClasses = FireClass.A,
                Rationale = $"未匹配到用途“{unit.Usage}”的专门规则,按一般 A 类轻危险级保守处理"
            };
        }
        return new ClassificationResult
        {
            UnitId = unit.Id,
            Hazard = rule.Hazard,
            FireClasses = rule.Classes,
            Rationale = rule.Basis
        };
    }
}
