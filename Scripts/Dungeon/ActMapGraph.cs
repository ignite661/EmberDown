using System.Collections.Generic;
using Godot;

namespace EmberDown.Dungeon;

/// <summary>
/// 单个命运星图节点（横向水平展开 · 众生平等地平线）：
/// - Col 0（左端起点） -> Col 4（中期喘息大宝箱） -> Col 9（战前最终篝火） -> Col 10（右端关底 Boss）
/// - 完整内嵌 RoomNodeData，无缝复用全部战斗、黑市、篝火、宝箱、奇遇与神谕房运行时逻辑。
/// </summary>
public sealed class ActMapNode
{
    public int Id { get; init; }
    public int Column { get; init; }
    public int Lane { get; init; }

    /// <summary>
    /// 在星图有效区域内的归一化坐标 (0..1, 0..1)，含手工感星座微偏。
    /// </summary>
    public Vector2 NormalizedPos { get; set; }

    public RoomNodeData Room { get; init; }
    public RoomType Type => Room.Type;

    /// <summary>
    /// 指向下一列的可选后继节点 Id 列表（严格无交叉单调前向 DAG）。
    /// </summary>
    public List<int> NextNodeIds { get; } = new();

    /// <summary>
    /// 预留给未来隐藏第四幕「三把钥匙 / 三枚神曲圣印」的强化标记。
    /// </summary>
    public bool HasFlameSeal { get; set; }

    public bool IsMidMilestone => Column == ActMapGraph.MidTreasureColumn;
    public bool IsBossNode => Type == RoomType.Boss;
}

/// <summary>
/// 单幕《杀戮尖塔》式横向分叉命运星图数据总账：
/// - Act I（地狱·万魔殿）/ Act II（炼狱）/ Act III（天堂）统一采用此结构；
/// - 记录玩家完整行进路径、当前节点、已锁定待进门的下一站目标及三圣印进度钩子。
/// </summary>
public sealed class ActMapGraph
{
    public const int TotalColumns = 11;
    public const int MidTreasureColumn = 4;
    public const int PreBossCampfireColumn = 9;
    public const int BossColumn = 10;

    public int ActNumber { get; init; } = 1;
    public string ActRoman { get; init; } = "ACT I";
    public string ActName { get; init; } = "万魔殿";
    public string ActSubtitle { get; init; } = "地狱篇 · 众生平衡之境";
    public string Epigraph { get; init; } = "Lasciate ogne speranza, voi ch'intrate";
    public int Seed { get; init; }

    public List<ActMapNode> Nodes { get; } = new();
    public Dictionary<int, ActMapNode> NodeById { get; } = new();
    public List<List<ActMapNode>> Columns { get; } = new();

    public int StartNodeId { get; set; }
    public int BossNodeId { get; set; }
    public int CurrentNodeId { get; set; }

    /// <summary>
    /// 玩家在星图中选定下一站、但尚未走进破土升起大门时，此处锁存待进入的节点 Id（-1 表示尚未选路）。
    /// </summary>
    public int PendingNextNodeId { get; set; } = -1;

    /// <summary>
    /// 按顺序记录走过的节点 Id 链路，用于在星图上刻画暗金已行轨迹。
    /// </summary>
    public List<int> VisitedOrder { get; } = new();

    /// <summary>
    /// 预留给未来隐藏第四幕的「三枚圣印」收集位掩码。
    /// </summary>
    public int CollectedSealsMask { get; set; }

    public ActMapNode CurrentNode => NodeById.TryGetValue(CurrentNodeId, out var n) ? n : null;
    public ActMapNode PendingNextNode => PendingNextNodeId >= 0 && NodeById.TryGetValue(PendingNextNodeId, out var n) ? n : null;

    public ActMapNode GetNode(int id) => NodeById.TryGetValue(id, out var n) ? n : null;

    public bool IsNodeReachableNow(int nodeId)
    {
        if (PendingNextNodeId >= 0)
            return nodeId == PendingNextNodeId;
        var cur = CurrentNode;
        return cur != null && cur.NextNodeIds.Contains(nodeId);
    }

    public HashSet<int> GetFutureSubtree(int startId)
    {
        var visited = new HashSet<int>();
        var queue = new Queue<int>();
        if (NodeById.ContainsKey(startId))
        {
            visited.Add(startId);
            queue.Enqueue(startId);
        }
        while (queue.Count > 0)
        {
            int id = queue.Dequeue();
            var node = NodeById[id];
            foreach (int nxt in node.NextNodeIds)
            {
                if (visited.Add(nxt))
                    queue.Enqueue(nxt);
            }
        }
        return visited;
    }

    /// <summary>
    /// 返回所有位于「从 anchorId 顺向抵达 targetId」有效路径上的节点 Id（含起终点），
    /// 用于悬停远期神谕/精英/宝箱时一次性照亮上游必经分支与下游未来子树！
    /// </summary>
    public HashSet<int> GetConnectingNodes(int anchorId, int targetId)
    {
        var result = new HashSet<int>();
        if (!NodeById.ContainsKey(anchorId) || !NodeById.ContainsKey(targetId))
            return result;

        var forward = GetFutureSubtree(anchorId);
        if (!forward.Contains(targetId))
            return result;

        // 反向邻接表，仅在 forward 子集内做 BFS 回溯
        var rev = new Dictionary<int, List<int>>();
        foreach (int id in forward)
        {
            var node = NodeById[id];
            foreach (int nxt in node.NextNodeIds)
            {
                if (!forward.Contains(nxt)) continue;
                if (!rev.TryGetValue(nxt, out var list))
                {
                    list = new List<int>();
                    rev[nxt] = list;
                }
                list.Add(id);
            }
        }

        var queue = new Queue<int>();
        result.Add(targetId);
        queue.Enqueue(targetId);
        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            if (!rev.TryGetValue(cur, out var parents)) continue;
            foreach (int p in parents)
            {
                if (result.Add(p))
                    queue.Enqueue(p);
            }
        }
        return result;
    }

    public bool IsEdgeVisited(int fromId, int toId)
    {
        for (int i = 0; i + 1 < VisitedOrder.Count; i++)
        {
            if (VisitedOrder[i] == fromId && VisitedOrder[i + 1] == toId)
                return true;
        }
        return false;
    }
}
