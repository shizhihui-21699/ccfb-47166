using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FireAssist.Core;

// 灭火器配置助手 —— Agent 宿主
// 用法: dotnet run -- [平面JSON路径] [模型服务地址]
// 模型服务默认指向本机仿真替身 http://127.0.0.1:5199 (FireAssist.MockModel)

var planPath = args.ElementAtOrDefault(0)
    ?? Path.Combine(AppContext.BaseDirectory, "floorplan-sample.json");
var endpoint = args.ElementAtOrDefault(1) ?? "http://127.0.0.1:5199/v1/chat/completions";

var plan = JsonSerializer.Deserialize<FloorPlan>(await File.ReadAllTextAsync(planPath),
    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    ?? throw new InvalidOperationException("平面文件解析失败");

Console.WriteLine($"已加载平面:{plan.Building} {plan.Floor},共 {plan.Units.Count} 个计算单元");
Console.WriteLine($"模型服务:{endpoint}\n");

var toolbox = new ToolBox(plan);
var messages = new JsonArray
{
    new JsonObject
    {
        ["role"] = "system",
        ["content"] = "你是灭火器配置助手。工程师给出楼层平面与用途后,你必须依次调用工具:" +
                      "classify_place(判定危险等级与火灾种类) → compute_required_level(按Q=K·S/U算灭火级别) " +
                      "→ select_extinguisher(选型,E类禁水型) → layout_points(按最大保护距离布点,每点2~5具)," +
                      "全部计算单元完成后输出配置方案。"
    },
    new JsonObject
    {
        ["role"] = "user",
        ["content"] = "请为以下楼层平面出具灭火器配置方案:\n```json\n"
                      + JsonSerializer.Serialize(plan, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) + "\n```"
    }
};

using var http = new HttpClient();
string? finalPlan = null;

for (int round = 1; round <= 24; round++)
{
    var request = new JsonObject
    {
        ["messages"] = JsonNode.Parse(messages.ToJsonString()),
        ["tools"] = ToolBox.Schemas()
    };
    var resp = await http.PostAsync(endpoint,
        new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json"));
    resp.EnsureSuccessStatusCode();
    var msg = JsonNode.Parse(await resp.Content.ReadAsStringAsync())!["choices"]![0]!["message"]!;

    var toolCalls = msg["tool_calls"]?.AsArray();
    if (toolCalls is null || toolCalls.Count == 0)
    {
        finalPlan = msg["content"]?.GetValue<string>();
        break;
    }

    // 原样回填 assistant 消息(含 tool_calls),再逐个执行工具并回填结果
    messages.Add(JsonNode.Parse(msg.ToJsonString()));
    foreach (var call in toolCalls)
    {
        var name = call!["function"]!["name"]!.GetValue<string>();
        var callArgs = JsonNode.Parse(call["function"]!["arguments"]!.GetValue<string>())!.AsObject();
        Console.WriteLine($"[第{round}轮] 模型调用工具 {name}({callArgs["unit_id"]})");
        var result = toolbox.Execute(name, callArgs);
        messages.Add(new JsonObject
        {
            ["role"] = "tool",
            ["tool_call_id"] = call["id"]!.GetValue<string>(),
            ["name"] = name,
            ["content"] = result.ToJsonString()
        });
    }
}

if (finalPlan is null)
{
    Console.Error.WriteLine("超过最大轮次仍未得到方案,请检查模型服务。");
    return 1;
}

Console.WriteLine("\n" + finalPlan);
var outPath = Path.Combine(Directory.GetCurrentDirectory(), "plan-output.md");
await File.WriteAllTextAsync(outPath, finalPlan);
Console.WriteLine($"\n方案已写入 {outPath}");
return 0;
