using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace FireAssist.Core;

/// <summary>
/// 计算工具集:Agent 宿主把模型发来的 tool_call 分派到这里执行。
/// 工具以 unit_id 引用当前楼层平面中的计算单元,平面由宿主加载。
/// </summary>
public sealed class ToolBox
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly FloorPlan _plan;
    private readonly Dictionary<string, ClassificationResult> _cls = new();
    private readonly Dictionary<string, ComputeResult> _calc = new();
    private readonly Dictionary<string, Selector.SelectionResult> _sel = new();

    public ToolBox(FloorPlan plan) => _plan = plan;

    private RoomUnit Unit(string id) =>
        _plan.Units.FirstOrDefault(u => u.Id == id)
        ?? throw new ArgumentException($"平面中不存在计算单元 {id}");

    public JsonNode Execute(string toolName, JsonObject args)
    {
        var unitId = args["unit_id"]?.GetValue<string>()
                     ?? throw new ArgumentException("缺少参数 unit_id");
        return toolName switch
        {
            "classify_place" => JsonSerializer.SerializeToNode(Classify(unitId), JsonOpts)!,
            "compute_required_level" => JsonSerializer.SerializeToNode(Compute(unitId), JsonOpts)!,
            "select_extinguisher" => JsonSerializer.SerializeToNode(Select(unitId), JsonOpts)!,
            "layout_points" => JsonSerializer.SerializeToNode(DoLayout(unitId), JsonOpts)!,
            _ => throw new ArgumentException($"未知工具 {toolName}")
        };
    }

    private ClassificationResult Classify(string unitId)
    {
        if (_cls.TryGetValue(unitId, out var cached)) return cached;
        var result = Classifier.Classify(Unit(unitId));
        _cls[unitId] = result;
        return result;
    }

    private ComputeResult Compute(string unitId)
    {
        if (_calc.TryGetValue(unitId, out var cached)) return cached;
        var result = Calculator.Compute(Unit(unitId), Classify(unitId));
        _calc[unitId] = result;
        return result;
    }

    private Selector.SelectionResult Select(string unitId)
    {
        if (_sel.TryGetValue(unitId, out var cached)) return cached;
        var calc = Compute(unitId);
        var result = Selector.Select(unitId, calc.FireClasses, calc.Hazard, calc.LevelUnit == "B");
        _sel[unitId] = result;
        return result;
    }

    private LayoutResult DoLayout(string unitId)
    {
        var calc = Compute(unitId);
        var sel = Select(unitId);
        return Layout.Solve(Unit(unitId), calc, sel.Model);
    }

    /// <summary>OpenAI 风格的工具定义,随请求发给模型服务</summary>
    public static JsonArray Schemas()
    {
        JsonObject UnitIdParams() => new()
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["unit_id"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "计算单元编号,如 R301"
                }
            },
            ["required"] = new JsonArray("unit_id")
        };

        JsonObject Tool(string name, string desc) => new()
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = name,
                ["description"] = desc,
                ["parameters"] = UnitIdParams()
            }
        };

        return new JsonArray
        {
            Tool("classify_place", "判定计算单元的危险等级(轻/中/严重)与火灾种类(A/B/C/D/E/F),给出规范依据"),
            Tool("compute_required_level", "按 Q=K·S/U 计算单元最小需配灭火级别,返回修正系数K、单位保护面积U、单具最小灭火级别、最大保护距离"),
            Tool("select_extinguisher", "按火灾种类选择灭火器类型(E类带电火灾禁用水型),并按危险等级确定满足单具最小灭火级别的型号"),
            Tool("layout_points", "在单元平面内布置配置点:任一点到最近配置点不超过最大保护距离,每点2~5具,返回各点坐标与具数")
        };
    }
}
