# 灭火器配置助手 (FireAssist)

物业公司内部使用的灭火器配置方案生成工具。工程师用楼层平面(房间用途、面积、消防设施)描述场所,
模型按 GB 50140-2005《建筑灭火器配置设计规范》调用计算工具,输出每个计算单元的配置方案。

公司系统隔离公网,真实大模型不可达,因此仓库内带一个**本机仿真模型服务(替身)**,
以 OpenAI 风格协议模拟"模型发起工具调用 → 宿主执行 → 模型成文"的完整链路;
接入真实模型时只需把 Agent 的 endpoint 指向真实服务,工具与协议不变。

## 结构

```
src/FireAssist.Core/       规范数据表与计算工具(不依赖网络)
  CodeTables.cs            GB 50140 数据表:U 值、K 系数、单具最小灭火级别、最大保护距离、灭火器规格
  Classifier.cs            场所判定:用途 → 危险等级(轻/中/严重) + 火灾种类(A/B/C/D/E/F)
  Calculator.cs            Q = K·S/U 灭火级别计算(E 类场所按 A 类方法)
  Selector.cs              选型:E 类带电火灾排除水型;按危险等级满足单具最小灭火级别
  Layout.cs                布点:贪心集合覆盖,任一点 ≤ 最大保护距离;每点 2~5 具
  ToolBox.cs               工具门面 + OpenAI 风格工具 schema
src/FireAssist.MockModel/  本机仿真模型服务(替身),监听 http://127.0.0.1:5199
src/FireAssist.Agent/      Agent 宿主:加载平面 → 与模型服务对话 → 执行工具 → 输出方案
data/floorplan-sample.json 楼层平面样例(虚构:和盛物业综合楼 3F,7 个计算单元)
```

## 运行

```bash
dotnet build FireAssist.slnx

# 终端 1:启动仿真模型服务
dotnet run --project src/FireAssist.MockModel

# 终端 2:运行 Agent(默认加载 data 平面样例并写入 plan-output.md)
dotnet run --project src/FireAssist.Agent

# 指定自己的平面文件 / 真实模型 endpoint
dotnet run --project src/FireAssist.Agent -- /path/to/plan.json http://model.internal/v1/chat/completions
```

## 规范要点(已编码进工具)

- **场所判定**:先定危险等级(轻/中/严重)与火灾种类,这是后续所有计算的输入。
- **E 类带电火灾不能配水型**:选型工具直接排除水型,并在结果中说明排除原因(见配电房/机房输出)。
- **灭火级别**:Q = K·S/U。K 按消火栓/自动灭火系统设置取 1.0/0.9/0.7/0.5;
  U 按火灾种类与危险等级查表(A 类 50/75/100 m²/A,B、C 类 0.5/1.0/1.5 m²/B)。
- **最大保护距离**(手提式):A 类 15/20/25 m,B、C 类 9/12/15 m;布点经覆盖校验,存在盲区会给出警告。
- **每个配置点 2~5 具**;一个计算单元不少于 2 具;装不下时自动增加配置点。

## 平面文件格式

```json
{
  "building": "...", "floor": "3F",
  "units": [
    { "id": "R301", "name": "综合办公室", "usage": "office",
      "x": 0, "y": 0, "w": 12, "h": 8,
      "hasHydrant": true, "hasSuppression": false }
  ]
}
```

房间以矩形近似(左下角坐标 x/y + 宽 w/高 h,单位米);`usage` 支持中文或英文关键词
(office / kitchen / electrical_room / datacenter / garage / archive / warehouse / corridor 等)。

## 已知简化(演示用)

- 布点按欧氏距离,未考虑墙体绕行;真实项目应换步行距离/平面图寻路。
- 厨房 F 类(烹饪油)仅提示,未配专用湿式化学灭火器型号。
- 仿真模型是确定性脚本,只覆盖"判定→计算→选型→布点"这一固定流程。
