using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace EmberDown.Dungeon;

/// <summary>
/// 经典《以撒的结合》5×5 网格地牢生成器（纯数学逻辑，零渲染耦合）：
/// 1. 从中心 (2, 2) 开始按“优先单邻格扩展（避免团成一坨、制造优雅分叉与死胡同）”生成 10 间连通房；
/// 2. 用 BFS 计算每个房间距起点的真实步数，最远叶子节点设为关底 Boss 房；
/// 3. 其余叶子节点依次分配金色遗物宝箱房 / 黑市商人房 / 余烬篝火房；
/// 4. 主干房间分配血月潮汐限时房 / 精英死斗房 / 暗黑奇遇房 (?) / 普通清剿房。
/// </summary>
public static class DungeonFloorGenerator
{
    private const int GridSize = 5;

    public static DungeonFloorData GenerateAct1Floor(int? seedOverride = null)
        => GenerateFloor(FloorBlueprint.CreateAct1SingleFloor(), seedOverride);

    public static DungeonFloorData GenerateFloor(FloorBlueprint blueprint, int? seedOverride = null)
    {
        blueprint ??= FloorBlueprint.CreateAct1SingleFloor();
        int seed = seedOverride ?? (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF);
        var rng = new Random(seed);

        for (int attempt = 0; attempt < 24; attempt++)
        {
            var floor = TryBuildFloor(blueprint, seed + attempt * 7919, rng, targetRooms: blueprint.TargetRooms);
            if (floor != null)
                return floor;
        }

        // 极端兜底：强制返回一份合法连通图
        return TryBuildFloor(blueprint, seed, new Random(seed), targetRooms: Math.Max(6, blueprint.TargetRooms - 1), relaxed: true);
    }

    private static DungeonFloorData TryBuildFloor(FloorBlueprint blueprint, int seed, Random rng, int targetRooms, bool relaxed = false)
    {
        var floor = new DungeonFloorData
        {
            ActNumber = blueprint.ActNumber,
            SubFloor = blueprint.SubFloor,
            ActTitle = blueprint.Title,
            FloorEnemyHpScale = blueprint.EnemyHpScale,
            Seed = seed,
            StartPos = new Vector2I(2, 2)
        };

        var occupied = new HashSet<Vector2I> { floor.StartPos };
        var frontier = new List<Vector2I> { floor.StartPos };

        // 1. 以撒经典扩张法则：避开已经拥有 >= 2 个相邻房间的格点，形成树状分支与死胡同！
        int safety = 0;
        while (occupied.Count < targetRooms && frontier.Count > 0 && safety++ < 250)
        {
            Vector2I current = frontier[rng.Next(frontier.Count)];
            var dirs = DoorDirectionExtensions.AllCardinals.OrderBy(_ => rng.Next()).ToArray();
            bool grew = false;

            foreach (var dir in dirs)
            {
                if (occupied.Count >= targetRooms)
                    break;

                Vector2I next = current + dir.ToOffset();
                if (!InBounds(next) || occupied.Contains(next))
                    continue;

                // 防止形成 2×2 实心方阵（以撒避免迷宫死板的关键技巧）
                if (!relaxed && CountOccupiedNeighbors(next, occupied) >= 2)
                    continue;

                if (rng.NextDouble() < 0.62 || occupied.Count < 4)
                {
                    occupied.Add(next);
                    frontier.Add(next);
                    grew = true;
                }
            }

            if (!grew && CountFreeNeighbors(current, occupied) == 0)
                frontier.Remove(current);
        }

        if (occupied.Count < 8)
            return null;

        // 2. 创建房间节点并自动打通所有相邻实体门
        foreach (var pos in occupied)
        {
            var node = new RoomNodeData
            {
                GridPos = pos,
                Type = pos == floor.StartPos ? RoomType.Start : RoomType.Combat,
                RoomSeed = seed ^ (pos.X * 73856093) ^ (pos.Y * 19349663)
            };
            foreach (var dir in DoorDirectionExtensions.AllCardinals)
            {
                if (occupied.Contains(pos + dir.ToOffset()))
                    node.Doors |= dir;
            }
            floor.Rooms[pos] = node;
        }

        // 3. BFS 计算真实深度
        ComputeDepths(floor);

        // 4. 挑选叶子节点（仅 1 扇门的死胡同）放置核心特殊房
        var nonStartRooms = floor.Rooms.Values.Where(r => r.GridPos != floor.StartPos).ToList();
        var leaves = nonStartRooms
            .Where(r => CountDoors(r.Doors) == 1)
            .OrderByDescending(r => r.DepthFromStart)
            .ToList();

        if (!relaxed && leaves.Count < 3)
            return null;

        // 4.1 最远叶子 -> Boss 房（熔炉屠夫）
        RoomNodeData bossRoom = leaves.Count > 0
            ? leaves[0]
            : nonStartRooms.OrderByDescending(r => r.DepthFromStart).First();
        bossRoom.Type = RoomType.Boss;
        floor.BossPos = bossRoom.GridPos;

        var used = new HashSet<Vector2I> { floor.StartPos, bossRoom.GridPos };

        RoomNodeData PickRoom(bool preferLeaf, bool preferNearStart = false, int minDepth = 1)
        {
            var pool = nonStartRooms.Where(r => !used.Contains(r.GridPos) && r.DepthFromStart >= minDepth).ToList();
            if (pool.Count == 0)
                pool = nonStartRooms.Where(r => !used.Contains(r.GridPos)).ToList();
            if (pool.Count == 0)
                return null;

            if (preferLeaf)
            {
                var leafPool = pool.Where(r => CountDoors(r.Doors) == 1).ToList();
                if (leafPool.Count > 0)
                    pool = leafPool;
            }

            return preferNearStart
                ? pool.OrderBy(r => r.DepthFromStart).ThenBy(_ => rng.Next()).First()
                : pool.OrderBy(_ => rng.Next()).First();
        }

        // 4.2 金色宝箱房（优先叶子，离起点不要太远，开局爽快开盲盒！）
        var treasure = PickRoom(preferLeaf: true, preferNearStart: true, minDepth: 1);
        if (treasure != null) { treasure.Type = RoomType.Treasure; used.Add(treasure.GridPos); }

        // 4.3 黑市商店（优先叶子）
        var shop = PickRoom(preferLeaf: true, preferNearStart: false, minDepth: 2);
        if (shop != null) { shop.Type = RoomType.Shop; used.Add(shop.GridPos); }

        // 4.4 余烬篝火房（优先叶子或中段房）
        var campfire = PickRoom(preferLeaf: true, preferNearStart: false, minDepth: 2);
        if (campfire != null) { campfire.Type = RoomType.Campfire; used.Add(campfire.GridPos); }

        // 4.5 血月潮汐限时割草房（1 间 Brotato 灵魂房！）
        var bloodTide = PickRoom(preferLeaf: false, preferNearStart: false, minDepth: 2);
        if (bloodTide != null) { bloodTide.Type = RoomType.BloodTide; used.Add(bloodTide.GridPos); }

        // 4.6 精英死斗房（1 间，中深层）
        var elite = PickRoom(preferLeaf: false, preferNearStart: false, minDepth: 2);
        if (elite != null) { elite.Type = RoomType.Elite; used.Add(elite.GridPos); }

        // 4.7 暗黑奇遇祭坛房（1 间）
        var mystery = PickRoom(preferLeaf: false, preferNearStart: false, minDepth: 1);
        if (mystery != null) { mystery.Type = RoomType.Event; used.Add(mystery.GridPos); }

        // 起始室默认已访问且安全清空，同时自动探测四周相邻房型！
        var startRoom = floor.Rooms[floor.StartPos];
        startRoom.Visited = true;
        startRoom.Discovered = true;
        startRoom.Cleared = true;
        DiscoverNeighbors(floor, startRoom);

        return floor;
    }

    public static void DiscoverNeighbors(DungeonFloorData floor, RoomNodeData room)
    {
        foreach (var dir in DoorDirectionExtensions.AllCardinals)
        {
            if ((room.Doors & dir) == 0) continue;
            var nb = floor.GetRoom(room.GridPos + dir.ToOffset());
            if (nb != null)
                nb.Discovered = true;
        }
    }

    private static void ComputeDepths(DungeonFloorData floor)
    {
        var q = new Queue<Vector2I>();
        var seen = new HashSet<Vector2I> { floor.StartPos };
        floor.Rooms[floor.StartPos].DepthFromStart = 0;
        q.Enqueue(floor.StartPos);

        while (q.Count > 0)
        {
            var cur = q.Dequeue();
            var curRoom = floor.Rooms[cur];
            foreach (var dir in DoorDirectionExtensions.AllCardinals)
            {
                if ((curRoom.Doors & dir) == 0) continue;
                var next = cur + dir.ToOffset();
                if (!seen.Add(next)) continue;
                if (floor.Rooms.TryGetValue(next, out var nr))
                {
                    nr.DepthFromStart = curRoom.DepthFromStart + 1;
                    q.Enqueue(next);
                }
            }
        }
    }

    private static bool InBounds(Vector2I p) =>
        p.X >= 0 && p.X < GridSize && p.Y >= 0 && p.Y < GridSize;

    private static int CountOccupiedNeighbors(Vector2I p, HashSet<Vector2I> occupied)
    {
        int c = 0;
        foreach (var dir in DoorDirectionExtensions.AllCardinals)
            if (occupied.Contains(p + dir.ToOffset())) c++;
        return c;
    }

    private static int CountFreeNeighbors(Vector2I p, HashSet<Vector2I> occupied)
    {
        int c = 0;
        foreach (var dir in DoorDirectionExtensions.AllCardinals)
        {
            var n = p + dir.ToOffset();
            if (InBounds(n) && !occupied.Contains(n)) c++;
        }
        return c;
    }

    private static int CountDoors(DoorDirection mask)
    {
        int c = 0;
        foreach (var dir in DoorDirectionExtensions.AllCardinals)
            if ((mask & dir) != 0) c++;
        return c;
    }
}
