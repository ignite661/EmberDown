using System;
using System.Collections.Generic;
using Godot;

namespace EmberDown.Dungeon;

/// <summary>
/// EmberDown 横向《杀戮尖塔》式整幕命运星图生成器：
/// - 11 列水平展开（左起点 -> 中期喘息大宝箱 -> 后段高危博弈/神谕 -> 战前篝火 -> 右端关底 Boss）；
/// - 严格非交叉美学连线（前段 1->3->3->3->1 菱形收束发育，后段 1->3->3->3->3->2->1 宏大博弈）；
/// - 保留欧皇高光（连续强化 + 稀有「神谕圣堂」）与非酋名场面（允许偶发双精英分岔），同时防死局劝退！
/// </summary>
public static class ActMapGenerator
{
    public static ActMapGraph GenerateAct1(int seed)
    {
        var rng = new Random(seed);
        var graph = new ActMapGraph
        {
            ActNumber = 1,
            ActRoman = "ACT I",
            ActName = "万魔殿",
            ActSubtitle = "地狱篇 · 众生平衡之境",
            Epigraph = "Lasciate ogne speranza, voi ch'intrate",
            Seed = seed
        };

        // 11 列节点数设计：对称而富有呼吸感的水平星盘几何
        // Col 0: 起点热身(1)
        // Col 1..3: 前段发育自选(3, 3, 3)
        // Col 4: 中期喘息大宝箱(1 · 全路线汇聚喘气!)
        // Col 5..8: 后段高能随机博弈(3, 3, 3, 3)
        // Col 9: 战前最终篝火(2 · 全路线整备)
        // Col 10: 关底熔炉屠夫(1)
        int[] laneCounts = { 1, 3, 3, 3, 1, 3, 3, 3, 3, 2, 1 };

        int nextId = 0;
        for (int col = 0; col < ActMapGraph.TotalColumns; col++)
        {
            var colList = new List<ActMapNode>();
            int count = laneCounts[col];

            for (int lane = 0; lane < count; lane++)
            {
                RoomType type = PickInitialType(col, lane, rng);
                var room = new RoomNodeData
                {
                    GridPos = new Vector2I(col, lane),
                    Type = type,
                    DepthFromStart = col,
                    RoomSeed = rng.Next(1000, 999999),
                    Visited = col == 0,
                    Discovered = true,
                    Cleared = false
                };

                // 直接锚定在《万魔殿》真实建筑与地貌 UV 坐标（0..1 全屏空间）：
                // 上路 = 高墙塔楼脊线与多雷灵魂暗云缘；中路 = 宏大火盆巨柱长廊；下路 = 深渊拱洞与沸腾熔岩河岸！
                Vector2 anchor = GetPandemoniumGeoAnchor(col, lane);
                bool fixedLandmark = col == 0 || col == ActMapGraph.MidTreasureColumn || col == ActMapGraph.BossColumn;
                float jx = fixedLandmark ? 0f : (float)(rng.NextDouble() * 2.0 - 1.0) * 0.0085f;
                float jy = fixedLandmark ? 0f : (float)(rng.NextDouble() * 2.0 - 1.0) * 0.014f;

                var node = new ActMapNode
                {
                    Id = nextId++,
                    Column = col,
                    Lane = lane,
                    NormalizedPos = new Vector2(
                        Mathf.Clamp(anchor.X + jx, 0.04f, 0.95f),
                        Mathf.Clamp(anchor.Y + jy, 0.22f, 0.78f)),
                    Room = room
                };

                colList.Add(node);
                graph.Nodes.Add(node);
                graph.NodeById[node.Id] = node;
            }

            graph.Columns.Add(colList);
        }

        // 精细化分配各列房型，确保体验既有尖塔式策略多样性，又绝不出现无聊全小怪或必死开局
        AssignAct1RoomTypes(graph, rng);

        // 构建严格无交叉、充满抉择张力的前向星轨连线
        BuildNonCrossingEdges(graph, rng);

        // 预留未来第四幕「燃焰精英」标记（在后段挑一只精英附着极淡烈焰印记）
        MarkOptionalFlameElite(graph, rng);

        graph.StartNodeId = graph.Columns[0][0].Id;
        graph.BossNodeId = graph.Columns[ActMapGraph.BossColumn][0].Id;
        graph.CurrentNodeId = graph.StartNodeId;
        graph.VisitedOrder.Add(graph.StartNodeId);
        return graph;
    }

    private static Vector2 GetPandemoniumGeoAnchor(int col, int lane) => (col, lane) switch
    {
        // Col 0: 左崖远方孤火入口
        (0, _) => new Vector2(0.058f, 0.470f),

        // Col 1..3: 左半段三层真实地貌（高墙屋脊 / 火盆长廊 / 熔岩拱洞）
        (1, 0) => new Vector2(0.155f, 0.338f),
        (1, 1) => new Vector2(0.148f, 0.482f),
        (1, 2) => new Vector2(0.160f, 0.628f),

        (2, 0) => new Vector2(0.252f, 0.318f),
        (2, 1) => new Vector2(0.246f, 0.490f),
        (2, 2) => new Vector2(0.256f, 0.646f),

        (3, 0) => new Vector2(0.354f, 0.306f),
        (3, 1) => new Vector2(0.348f, 0.498f),
        (3, 2) => new Vector2(0.358f, 0.678f),

        // Col 4: 中央雕塑柱廊堡垒正心 —— 中期喘息圣棺！
        (4, _) => new Vector2(0.464f, 0.502f),

        // Col 5..8: 右半段高危博弈（上路高穹塔廊 / 中路东段长廊 / 下路熔岩河与黑曜岩崖）
        (5, 0) => new Vector2(0.562f, 0.308f),
        (5, 1) => new Vector2(0.560f, 0.510f),
        (5, 2) => new Vector2(0.558f, 0.692f),

        (6, 0) => new Vector2(0.652f, 0.310f),
        (6, 1) => new Vector2(0.646f, 0.516f),
        (6, 2) => new Vector2(0.654f, 0.722f),

        (7, 0) => new Vector2(0.742f, 0.282f),
        (7, 1) => new Vector2(0.748f, 0.516f),
        (7, 2) => new Vector2(0.746f, 0.718f),

        (8, 0) => new Vector2(0.822f, 0.312f),
        (8, 1) => new Vector2(0.826f, 0.506f),
        (8, 2) => new Vector2(0.822f, 0.686f),

        // Col 9: 战前双篝火（高塔瞭望火 vs 崖边营火）
        (9, 0) => new Vector2(0.878f, 0.382f),
        (9, 1) => new Vector2(0.878f, 0.592f),

        // Col 10: 东部风暴主堡熔炉口 —— 关底熔炉屠夫！
        _ => new Vector2(0.934f, 0.482f)
    };

    private static RoomType PickInitialType(int col, int lane, Random rng)
    {
        if (col == 0) return RoomType.Combat;
        if (col == ActMapGraph.MidTreasureColumn) return RoomType.Treasure;
        if (col == ActMapGraph.PreBossCampfireColumn) return RoomType.Campfire;
        if (col == ActMapGraph.BossColumn) return RoomType.Boss;
        return RoomType.Combat;
    }

    private static void AssignAct1RoomTypes(ActMapGraph graph, Random rng)
    {
        // Col 1（前段首分岔 · 发育起手：保证 1 篝火 + 1 问号奇遇 + 1 普通小怪，零高压劝退）
        AssignShuffledColumn(graph.Columns[1], new[] { RoomType.Combat, RoomType.Campfire, RoomType.Event }, rng);

        // Col 2（前段发育进阶：1 甜点精英 + 1 黑市商店 + 1 普通战/血月潮汐）
        RoomType col2Third = rng.NextDouble() < 0.45 ? RoomType.BloodTide : RoomType.Combat;
        AssignShuffledColumn(graph.Columns[2], new[] { RoomType.Elite, RoomType.Shop, col2Third }, rng);

        // Col 3（大宝箱前冲刺：可赌高压精英/潮汐，或走奇遇/篝火稳过渡）
        RoomType[] col3Pool = rng.NextDouble() < 0.50
            ? new[] { RoomType.Elite, RoomType.Event, RoomType.Combat }
            : new[] { RoomType.BloodTide, RoomType.Campfire, RoomType.Combat };
        AssignShuffledColumn(graph.Columns[3], col3Pool, rng);

        // Col 4：全路线必经「中期喘息大宝箱」
        graph.Columns[ActMapGraph.MidTreasureColumn][0].Room.Type = RoomType.Treasure;

        // Col 5..8（后段高随机博弈核心区！每局充满欧皇神谕与非酋双精英名场面）
        // 先选定 1~2 处神谕圣堂位置，确保玩家每局都能在后段至少望见 1 座高光「神谕关」
        int oracleColPrimary = rng.Next(5, 8); // Col 5, 6, or 7
        int oracleLanePrimary = rng.Next(0, 3);
        bool hasSecondOracle = rng.NextDouble() < 0.30; // 30% 欧皇局刷出第二座神谕关！
        int oracleColSecond = oracleColPrimary == 7 ? 8 : oracleColPrimary + 1;
        int oracleLaneSecond = rng.Next(0, 3);

        // 决定是否有 1 列制造经典「双精英高压戏码」（35% 概率在 Col 6 或 Col 7 出现双精英）
        int doubleEliteCol = rng.NextDouble() < 0.42 ? rng.Next(6, 8) : -1;

        for (int col = 5; col <= 8; col++)
        {
            var nodes = graph.Columns[col];
            RoomType[] types = new RoomType[3];

            if (col == doubleEliteCol)
            {
                // 经典非酋/高回报血压局：两扇精英门 + 一扇高价值或奇遇/补给门！
                types[0] = RoomType.Elite;
                types[1] = RoomType.Elite;
                types[2] = rng.NextDouble() < 0.55 ? RoomType.Campfire : RoomType.Shop;
                Shuffle(types, rng);
            }
            else
            {
                for (int lane = 0; lane < 3; lane++)
                    types[lane] = RollLateGameRoom(col, rng);

                // 防止单列 3 个完全相同的无聊房型
                if (types[0] == types[1] && types[1] == types[2])
                    types[1] = types[0] == RoomType.Combat ? RoomType.Elite : RoomType.Combat;
            }

            for (int lane = 0; lane < 3; lane++)
                nodes[lane].Room.Type = types[lane];

            if (col == oracleColPrimary)
                nodes[oracleLanePrimary].Room.Type = RoomType.Oracle;
            if (hasSecondOracle && col == oracleColSecond)
                nodes[oracleLaneSecond].Room.Type = RoomType.Oracle;
        }

        // 确保后段（Col 5..8）至少有 1 间黑市商店与 1 间血月潮汐，避免体验偏科
        EnsureRoomTypeInRange(graph, 5, 8, RoomType.Shop, rng);
        EnsureRoomTypeInRange(graph, 5, 8, RoomType.BloodTide, rng);

        // Col 9：战前最终篝火（全员整备）
        foreach (var n in graph.Columns[ActMapGraph.PreBossCampfireColumn])
            n.Room.Type = RoomType.Campfire;

        // Col 10：关底固定 Boss
        graph.Columns[ActMapGraph.BossColumn][0].Room.Type = RoomType.Boss;
    }

    private static RoomType RollLateGameRoom(int col, Random rng)
    {
        double r = rng.NextDouble();
        if (col == 5)
        {
            if (r < 0.28) return RoomType.Combat;
            if (r < 0.50) return RoomType.BloodTide;
            if (r < 0.72) return RoomType.Elite;
            if (r < 0.88) return RoomType.Event;
            return RoomType.Shop;
        }

        if (r < 0.24) return RoomType.Combat;
        if (r < 0.48) return RoomType.Elite;
        if (r < 0.62) return RoomType.BloodTide;
        if (r < 0.76) return RoomType.Event;
        if (r < 0.89) return RoomType.Shop;
        return RoomType.Campfire;
    }

    private static void EnsureRoomTypeInRange(ActMapGraph graph, int minCol, int maxCol, RoomType required, Random rng)
    {
        for (int c = minCol; c <= maxCol; c++)
        {
            foreach (var n in graph.Columns[c])
            {
                if (n.Type == required)
                    return;
            }
        }

        // 优先替换一个普通战斗房或奇遇房，绝不覆盖神谕关
        var candidates = new List<ActMapNode>();
        for (int c = minCol; c <= maxCol; c++)
        {
            foreach (var n in graph.Columns[c])
            {
                if (n.Type is RoomType.Combat or RoomType.Event)
                    candidates.Add(n);
            }
        }
        if (candidates.Count > 0)
        {
            candidates[rng.Next(candidates.Count)].Room.Type = required;
        }
        else
        {
            var fallback = graph.Columns[minCol][rng.Next(graph.Columns[minCol].Count)];
            if (fallback.Type != RoomType.Oracle)
                fallback.Room.Type = required;
        }
    }

    private static void BuildNonCrossingEdges(ActMapGraph graph, Random rng)
    {
        for (int col = 0; col < ActMapGraph.TotalColumns - 1; col++)
        {
            var curr = graph.Columns[col];
            var next = graph.Columns[col + 1];

            // 单点向外发散（起点 Col 0 -> Col 1，中期宝箱 Col 4 -> Col 5）
            if (curr.Count == 1)
            {
                foreach (var target in next)
                    curr[0].NextNodeIds.Add(target.Id);
                continue;
            }

            // 全线汇聚单点（Col 3 -> 中期宝箱 Col 4，战前篝火 Col 9 -> Boss Col 10）
            if (next.Count == 1)
            {
                foreach (var src in curr)
                    src.NextNodeIds.Add(next[0].Id);
                continue;
            }

            // 3 -> 2 收束到战前双篝火（严格无交叉：上->上，中->上+下，下->下）
            if (curr.Count == 3 && next.Count == 2)
            {
                curr[0].NextNodeIds.Add(next[0].Id);
                curr[1].NextNodeIds.Add(next[0].Id);
                curr[1].NextNodeIds.Add(next[1].Id);
                curr[2].NextNodeIds.Add(next[1].Id);
                continue;
            }

            // 标准 3 -> 3 尖塔式非交叉随机分叉：
            // 每条车道必定直连对应车道，并按不交叉规则随机生出 1~2 条斜向换道分支（形成双门/三门博弈！）
            for (int i = 0; i < 3; i++)
                curr[i].NextNodeIds.Add(next[i].Id);

            // 上中通道（0 与 1 之间二选一斜向桥接，避免 X 交叉！）
            int upperBridge = rng.Next(0, 3);
            if (upperBridge == 0)
                AddUnique(curr[0].NextNodeIds, next[1].Id);
            else if (upperBridge == 1)
                AddUnique(curr[1].NextNodeIds, next[0].Id);
            else
            {
                // 偶尔两边都不跨，留给中下跨道，让分叉节奏错落有致
                if (rng.NextDouble() < 0.65)
                    AddUnique(curr[0].NextNodeIds, next[1].Id);
            }

            // 中下通道（1 与 2 之间二选一斜向桥接，绝不交叉！）
            int lowerBridge = rng.Next(0, 3);
            if (lowerBridge == 0)
                AddUnique(curr[1].NextNodeIds, next[2].Id);
            else if (lowerBridge == 1)
                AddUnique(curr[2].NextNodeIds, next[1].Id);
            else
            {
                if (rng.NextDouble() < 0.65)
                    AddUnique(curr[2].NextNodeIds, next[1].Id);
            }

            // 确保每个节点至少保持有序排布（从上到下）
            foreach (var n in curr)
                n.NextNodeIds.Sort((a, b) => graph.NodeById[a].Lane.CompareTo(graph.NodeById[b].Lane));
        }
    }

    private static void MarkOptionalFlameElite(ActMapGraph graph, Random rng)
    {
        var elites = new List<ActMapNode>();
        for (int c = 5; c <= 8; c++)
        {
            foreach (var n in graph.Columns[c])
            {
                if (n.Type == RoomType.Elite)
                    elites.Add(n);
            }
        }
        if (elites.Count > 0)
            elites[rng.Next(elites.Count)].HasFlameSeal = true;
    }

    private static void AssignShuffledColumn(List<ActMapNode> nodes, RoomType[] pool, Random rng)
    {
        Shuffle(pool, rng);
        for (int i = 0; i < nodes.Count && i < pool.Length; i++)
            nodes[i].Room.Type = pool[i];
    }

    private static void Shuffle<T>(T[] arr, Random rng)
    {
        for (int i = arr.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (arr[i], arr[j]) = (arr[j], arr[i]);
        }
    }

    private static void AddUnique(List<int> list, int val)
    {
        if (!list.Contains(val))
            list.Add(val);
    }
}
