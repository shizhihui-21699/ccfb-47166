namespace FireAssist.Core;

/// <summary>
/// 布点:保证计算单元内任一点到最近配置点的步行距离不超过该类型的最大保护距离,
/// 每个配置点 2~5 具,单元总灭火级别不低于 Q。
/// 算法:贪心集合覆盖(候选点网格化) + 具数均衡分配。
/// </summary>
public static class Layout
{
    public static LayoutResult Solve(RoomUnit unit, ComputeResult calc, ExtinguisherModel model)
    {
        double r = calc.MaxProtectDistance;
        bool useB = calc.LevelUnit == "B";
        double perExt = useB ? model.RatingB : model.RatingA;

        // 1) 采样点:单元内按 r/4 网格采样(任一点代表其邻域)
        var samples = GridPoints(unit, r / 4).ToList();
        // 2) 候选配置点:按 r/2 网格(靠门口/通道的粗粒度近似)
        var candidates = GridPoints(unit, r / 2).ToList();

        // 3) 贪心集合覆盖
        var chosen = GreedyCover(candidates, samples, r);
        // 兜底:极小房间候选为空时,至少在几何中心设一个配置点
        if (chosen.Count == 0)
            chosen.Add(new Pt(Math.Round(unit.X + unit.W / 2, 2), Math.Round(unit.Y + unit.H / 2, 2)));

        // 4) 计算总具数:满足 Q,且每点至少 2 具
        int needByQ = (int)Math.Ceiling(calc.Q / perExt);
        int total = Math.Max(needByQ, chosen.Count * CodeTables.MinPerPoint);

        // 5) 若每点上限 5 具装不下,则增加配置点(在候选中补离已选点最远的点)
        while (total > chosen.Count * CodeTables.MaxPerPoint)
        {
            var extra = FarthestCandidate(candidates, chosen);
            if (extra is null) break;
            chosen.Add(extra);
        }

        // 6) 均衡分配具数,每点 2~5
        var points = chosen.Select(p => new LayoutPoint { X = p.X, Y = p.Y, ModelCode = model.Code }).ToList();
        Distribute(points, total);

        // 7) 覆盖校验
        bool coverageOk = samples.All(s => points.Any(p => Dist(p.X, p.Y, s.X, s.Y) <= r + 1e-6));

        double totalLevel = points.Sum(p => p.Count) * perExt;
        string note = coverageOk
            ? $"覆盖校验通过:任一点至最近配置点 ≤ {r}m"
            : $"警告:存在覆盖盲区,请增加配置点或改用推车式灭火器";

        return new LayoutResult
        {
            UnitId = unit.Id,
            Points = points,
            TotalCount = points.Sum(p => p.Count),
            TotalLevel = totalLevel,
            LevelUnit = calc.LevelUnit,
            MaxProtectDistance = r,
            CoverageOk = coverageOk,
            Note = note
        };
    }

    private record Pt(double X, double Y);

    private static IEnumerable<Pt> GridPoints(RoomUnit u, double step)
    {
        // 网格步长不得超过房间边长,保证狭长房间(如走廊)也有采样点
        step = Math.Min(Math.Max(step, 0.5), Math.Min(u.W, u.H));
        for (double x = u.X + step / 2; x < u.X + u.W; x += step)
        for (double y = u.Y + step / 2; y < u.Y + u.H; y += step)
            yield return new Pt(Math.Round(x, 2), Math.Round(y, 2));
    }

    private static List<Pt> GreedyCover(List<Pt> candidates, List<Pt> samples, double r)
    {
        var uncovered = new HashSet<Pt>(samples);
        var chosen = new List<Pt>();
        while (uncovered.Count > 0)
        {
            var best = candidates
                .Where(c => !chosen.Contains(c))
                .Select(c => (c, gain: uncovered.Count(s => Dist(c.X, c.Y, s.X, s.Y) <= r)))
                .OrderByDescending(t => t.gain)
                .FirstOrDefault();
            if (best.c is null || best.gain == 0) break;
            chosen.Add(best.c);
            uncovered.RemoveWhere(s => Dist(best.c.X, best.c.Y, s.X, s.Y) <= r);
        }
        return chosen;
    }

    private static Pt? FarthestCandidate(List<Pt> candidates, List<Pt> chosen) =>
        candidates.Where(c => !chosen.Contains(c))
                  .Select(c => (c, d: chosen.Min(p => Dist(c.X, c.Y, p.X, p.Y))))
                  .OrderByDescending(t => t.d)
                  .Select(t => t.c)
                  .FirstOrDefault();

    private static void Distribute(List<LayoutPoint> points, int total)
    {
        foreach (var p in points) p.Count = CodeTables.MinPerPoint;
        int remaining = total - points.Count * CodeTables.MinPerPoint;
        int i = 0;
        while (remaining > 0 && points.Any(p => p.Count < CodeTables.MaxPerPoint))
        {
            var p = points[i % points.Count];
            if (p.Count < CodeTables.MaxPerPoint) { p.Count++; remaining--; }
            i++;
        }
    }

    private static double Dist(double x1, double y1, double x2, double y2) =>
        Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
}
