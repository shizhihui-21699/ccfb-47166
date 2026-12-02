using System.Text.Json;
using System.Text.Json.Nodes;

// 本机仿真模型服务(替身):
// 公司系统隔离公网,真实大模型不可达。本服务以 OpenAI 风格的 /v1/chat/completions
// 协议模拟一个"会按规范流程调用计算工具、最后撰写方案"的模型,
// 用于打通并验证 Agent 宿主与工具链路;接入真实模型时只需替换 endpoint。

var app = WebApplication.CreateBuilder(args).Build();

// 规范流程的四个阶段,模型按此顺序为每个计算单元调用工具
string[] stages = { "classify_place", "compute_required_level", "select_extinguisher", "layout_points" };

app.MapPost("/v1/chat/completions", (JsonNode body) =>
{
    var messages = body["messages"]!.AsArray();

    // 1) 从用户消息中提取楼层平面 JSON(fenced code block)
    var userText = messages.First(m => m!["role"]!.GetValue<string>() == "user")!["content"]!.GetValue<string>();
    var planJson = ExtractFence(userText);
    var plan = JsonNode.Parse(planJson)!;
    var building = plan["building"]!.GetValue<string>();
    var floor = plan["floor"]!.GetValue<string>();
    var unitIds = plan["units"]!.AsArray().Select(u => u!["id"]!.GetValue<string>()).ToList();

    // 2) 统计对话中已有的工具结果(按 工具名+单元 计)
    var done = messages.Where(m => m!["role"]!.GetValue<string>() == "tool")
        .Select(m => (name: m!["name"]!.GetValue<string>(),
                      unit: JsonNode.Parse(m["content"]!.GetValue<string>())!["UnitId"]!.GetValue<string>()))
        .ToHashSet();

    // 3) 找到第一个尚未完成的阶段,为该阶段所有未完成的单元发起并行工具调用
    foreach (var stage in stages)
    {
        var missing = unitIds.Where(id => !done.Contains((stage, id))).ToList();
        if (missing.Count == 0) continue;

        var calls = new JsonArray();
        for (int i = 0; i < missing.Count; i++)
        {
            calls.Add(new JsonObject
            {
                ["id"] = $"call_{stage}_{missing[i]}",
                ["type"] = "function",
                ["function"] = new JsonObject
                {
                    ["name"] = stage,
                    ["arguments"] = JsonSerializer.Serialize(new { unit_id = missing[i] })
                }
            });
        }
        return ChatMessage(null, calls);
    }

    // 4) 四个阶段全部完成 → 汇总工具结果,撰写最终方案
    var results = messages.Where(m => m!["role"]!.GetValue<string>() == "tool")
        .Select(m => (name: m!["name"]!.GetValue<string>(), data: JsonNode.Parse(m["content"]!.GetValue<string>())!))
        .ToLookup(t => t.data["UnitId"]!.GetValue<string>());

    var plan_units = plan["units"]!.AsArray().ToDictionary(u => u!["id"]!.GetValue<string>(), u => u!);
    var md = ComposePlan(building, floor, unitIds, plan_units, results);
    return ChatMessage(md, null);
});

app.Run("http://127.0.0.1:5199");

// ---------- 辅助 ----------

static string ExtractFence(string text)
{
    var start = text.IndexOf("```json", StringComparison.Ordinal);
    if (start < 0) return text;
    start = text.IndexOf('\n', start) + 1;
    var end = text.IndexOf("```", start, StringComparison.Ordinal);
    return text[start..end];
}

static IResult ChatMessage(string? content, JsonArray? toolCalls)
{
    var msg = new JsonObject { ["role"] = "assistant" };
    msg["content"] = content;
    if (toolCalls is not null) msg["tool_calls"] = toolCalls;
    return Results.Json(new JsonObject
    {
        ["choices"] = new JsonArray(new JsonObject { ["message"] = msg })
    });
}

static string ComposePlan(string building, string floor, List<string> unitIds,
    Dictionary<string, JsonNode> units, ILookup<string, (string name, JsonNode data)> results)
{
    var sb = new System.Text.StringBuilder();
    sb.AppendLine($"# 灭火器配置方案 — {building} {floor}");
    sb.AppendLine();
    sb.AppendLine("依据 GB 50140-2005《建筑灭火器配置设计规范》,经场所判定、灭火级别计算、选型与布点四步得出:");
    sb.AppendLine();

    int totalExt = 0;
    foreach (var id in unitIds)
    {
        var unit = units[id];
        var cls = results[id].First(t => t.name == "classify_place").data;
        var calc = results[id].First(t => t.name == "compute_required_level").data;
        var sel = results[id].First(t => t.name == "select_extinguisher").data;
        var lay = results[id].First(t => t.name == "layout_points").data;

        string hazardCn = cls["Hazard"]!.GetValue<string>() switch { "Serious" => "严重危险级", "Medium" => "中危险级", _ => "轻危险级" };
        sb.AppendLine($"## {id} {unit["name"]}");
        sb.AppendLine($"- **场所判定**:{hazardCn},火灾种类 {cls["FireClasses"]}。{cls["Rationale"]}");
        sb.AppendLine($"- **灭火级别**:{calc["Formula"]},单具最低 {calc["MinSingleLevel"]}{calc["LevelUnit"]},最大保护距离 {calc["MaxProtectDistance"]}m");
        sb.AppendLine($"- **选型**:{sel["Model"]!["Code"]}({sel["Model"]!["AgentType"]})");
        var excluded = sel["ExcludedTypes"]!.AsArray();
        if (excluded.Count > 0)
            sb.AppendLine($"  - 排除:{string.Join(";", excluded.Select(e => e!.GetValue<string>()))}");
        sb.AppendLine($"- **布点**:{lay["Points"]!.AsArray().Count} 个配置点,共 {lay["TotalCount"]} 具,合计 {lay["TotalLevel"]}{lay["LevelUnit"]}({lay["Note"]})");
        int pi = 1;
        foreach (var p in lay["Points"]!.AsArray())
            sb.AppendLine($"  - P{pi++}:坐标 ({p!["X"]}, {p["Y"]}),{p["ModelCode"]} × {p["Count"]} 具");
        sb.AppendLine();
        totalExt += lay["TotalCount"]!.GetValue<int>();
    }

    sb.AppendLine("---");
    sb.AppendLine($"**全层合计:{totalExt} 具。** 每个配置点 2~5 具,任一位置至最近配置点距离均不超过对应火灾种类的最大保护距离。");
    return sb.ToString();
}
