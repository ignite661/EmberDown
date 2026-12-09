# EmberDown · Act I 地牢探索、刷怪导演与局内构筑架构设计书

> 定案日期：2026-12-09 · 架构设计：星喵 · 协同实现：星喵 & 夕娜  
> 核心定位：**《以撒的结合》实体门网格地牢 × 《土豆兄弟》并行刷怪轨道引擎 × 重局内机制质变 Build**

---

## 1. 核心设计铁律

1. **纯正局内滚雪球肉鸽（拒绝轻局内、重局外数值肝）**：
   - 不靠局外永久数值堆砌过关；单局内通过**探索全层房间 → 搜刮金色宝箱 / 黑市 / 篝火锻造质变 / 恶魔奇遇**完成从基础武装到离谱清屏的爽快蜕变，战败重开换新流派继续上头。
2. **实体门沉浸探索 + 零拖沓回溯**：
   - 玩家在 `640×360`（1.0～1.15 屏）2.5D 暗黑庭院内战斗与移动，推开房间四向实体哥特大门切换房间，不弹强打断式选关菜单；
   - **防枯燥红线**：已清房间不再刷怪、玩家移速 **`+35%`**，并且点击右上角极简小地图（`Tab` 可展开）上的**任意已探明清空房间可 1 秒余烬瞬移**（兼顾以撒式“残血回篝火 / 攒钱回商店”的运营深度与零跑图垃圾时间）。
3. **绝对公平的 2.5D 动作刷怪**：
   - 严禁贴脸无预警刷怪，严禁四面同帧齐扑压死 `Shift` 翻滚冷却（`1.15s`）。一切刷怪走**地面裂土法阵预警 + 踩中自动挪位 + 全局攻击令牌池**。

---

## 2. 模块 A：以撒式网格地牢系统（`Scripts/Dungeon/`）

### 2.1 数据结构
- `Scripts/Dungeon/RoomType.cs`（枚举）：
  - `Start`（起始室）
  - `Combat`（普通清剿战斗房）
  - `BloodTide`（血月潮汐限时割草房 · Brotato 灵魂变体）
  - `Elite`（高危精英死斗房 · 必掉稀有遗物 + 大额金币）
  - `Treasure`（金色遗物宝箱房 · 每幕必刷 1 间，石台 3 选 1 质变遗物）
  - `Campfire`（余烬篝火锻造房 · 每幕必刷 1 间，回血 40% OR 武器锻造升级/Lv.3·Lv.5 质变改造）
  - `Shop`（黑市商人房 · 每幕必刷 1 间，摆摊 3 件遗物 + 1 瓶血药）
  - `Event`（暗黑碎片化奇遇祭坛 `?` · 每幕 1～2 间）
  - `Secret`（隐藏裂缝房 · 可选彩蛋，用爆炸/重刀破墙进入）
  - `Boss`（关底 Boss 房 · Act I 熔炉屠夫）

- `Scripts/Dungeon/RoomNodeData.cs`：
  - `Vector2I GridPos`（在 `5×5` 网格中的坐标）
  - `RoomType Type`
  - `int DepthFromStart`（距起点的 BFS 步数，用于驱动怪物预算难度）
  - `bool Visited`, `bool Cleared`, `bool Discovered`（相邻房间自动显示轮廓与房型图标）
  - `DoorMask Doors`（`North / South / East / West` 四向连通掩码）
  - `int RoomSeed`（固定单房随机种子，决定地形装饰、战利品与事件 ID）

- `Scripts/Dungeon/DungeonFloorGenerator.cs`：
  - **Act I 生成规则（9～11 间连通房间）**：
    1. 从 `(2, 2)` 设为 `Start`，使用带死胡同偏好（`<= 2` 邻格）的随机扩展生成 `10` 个连通格，保证至少有 `3～4` 个叶子节点（死胡同房间）。
    2. 取距 `Start` BFS 距离最远的叶子节点设为 **`Boss`**（确保 Boss 房仅 1 扇入口门，前置不直连起始室）。
    3. 其余叶子节点依次分配为：**`Treasure`**（1 间）、**`Shop`**（1 间）、**`Campfire`**（1 间，若叶子不足则放中段主路）。
    4. 中间连通格分配 `1～2` 间 **`Event`**、`1` 间 **`BloodTide`**、`1` 间 **`Elite`**（`Depth >= 3`）、其余全部为 **`Combat`**。
    5. 可选在拥有 `>= 2` 个非 Boss 邻居的空格生成 1 间 **`Secret`**（墙面裂纹入口）。

### 2.2 2.5D 四向实体门布局与视觉识别（`Scripts/Dungeon/RoomDoor.cs`）
房间行走范围延续 `WalkMinY = 156f`, `WalkMaxY = 328f`, 房间标准宽度 `640f`（Boss/精英房可放宽至 `760f`）：
- **北门（North）**：正后墙中央 `(width * 0.5f, 152f)` — 完整正面高大哥特石拱门。
- **西门（West） / 东门（East）**：左右墓道侧门 `(22f, 242f)` 与 `(width - 22f, 242f)` — 侧面铁栅石门。
- **南门（South）**：底边中央 `(width * 0.5f, 334f)` — 向下延伸的残破哥特石阶 + 两侧低矮火盆 + 地面微光引导符文（绝不遮挡战斗视野）。
- **门框房型预告（一眼识别隔壁是啥！）**：
  - `Treasure`：鎏金雕花拱框 + 金色微尘
  - `Campfire`：暖橙火星石门
  - `Shop`：悬挂幽蓝提灯 + 钱币徽记
  - `Event`：诡异紫雾与 `?` 符文
  - `Elite` / `Boss`：巨型血红熔岩骷髅铁门
- **锁门与开门演出**：进入未清战斗房时四门轰然落下铁栅（带金属重击音效）；清房瞬间所有门栅升起、门楣符文点亮，走进门区触发 `0.22s` 淡黑切房，玩家自动出现在目标房间对应入口门内侧安全位置。

### 2.3 右上角极简小地图（`Scripts/UI/DungeonMinimapHud.cs`）
- 默认紧凑尺寸 `~88×88px` 悬于右上角（高通透暗黑玻璃底，零视觉噪音）：
  - 当前房：亮橙/星蓝脉冲方格；已清房：深灰实心格；相邻未进房：暗边框 + 极简房型微标（金宝箱 / 火苗 / 钱袋 / `?` / 骷髅）。
- 按 `Tab` 平滑放大至屏幕中央，点击任意 `Cleared` 房间即刻播放余烬传送闪光切房。

---

## 3. 模块 B：土豆兄弟式并行刷怪导演（`Scripts/Combat/WaveDirector.cs`）

彻底取代现有 `StageController.cs` 的单线固定队列 `_spawnQueue`，拆分为纯数据驱动的并行时间轴调度器：

### 3.1 数据结构
```csharp
public enum RoomCombatMode
{
    Exterminate,     // 清剿全部轨道波次即胜
    TimedBloodTide,  // 土豆兄弟式限时 35~42s 潮汐割草，归零瞬间清屏 + 全图磁吸金币
    BossFight        // 首领独立阶段制
}

public enum SpawnPattern
{
    GroundMarker,    // 地面 0.85s 暗红裂土法阵预警 -> 破土动画（踩中自动挪位）
    SideAmbush       // 版边 0.50s 猩红箭标预警 -> 侧翼冲入
}

public sealed class SpawnTrack
{
    public string EnemyId;
    public float StartTime;          // 轨道启动秒数
    public float EndTime;            // 轨道停刷秒数（Exterminate 模式下决定总刷新轮次）
    public float BaseInterval;       // 初始刷新间隔
    public float IntervalDecay;      // 每次刷新后间隔递减值（制造渐进压迫感）
    public float MinInterval;        // 最小间隔下限
    public int MinCount;             // 单次聚团最少数量
    public int MaxCount;             // 单次聚团最多数量
    public float ClusterRadius;      // 聚团半径（如 36px 聚堆爽快 AOE / 180px 分散包抄）
    public SpawnPattern Pattern;
}
```

### 3.2 四大核心调度法则
1. **地面裂土法阵预警（Brotato Red-X 升级版）**：
   - 生成目标点前强制校验：`dist(pos, player) >= 96f` 且在可行走区 `[44..width-44, 168..318]` 内。
   - 先生成 `SpawnTelegraphNode`（暗红裂土符文阵 + 碎石震颤，持续 `0.85s`）。
   - **防贴脸踩中重定位**：倒计时到 `0.0s` 生成前若玩家刻意站在 `dist < 38f` 内，自动偏移至 `90~130px` 外的安全邻点再出怪（既防赖皮吞怪，又保留高手“半步蹲点秒刷”的操作红利！）。
2. **同屏硬上限 + 零冷场加速**：
   - 普通房同屏上限 `MaxAlive = 7`；血月潮汐房 `MaxAlive = 13`。
   - **零冷场加速**：在 `TimedBloodTide` 或多波 `Exterminate` 中，一旦场上 `_aliveEnemies == 0` 且仍有未结束轨道，立刻将最近一条就绪轨道的冷却压缩至 `0.35s`，杜绝发呆等怪！
3. **全局攻击令牌池（`AttackTokenPool`）**：
   - 保护 2.5D 窄路动作手感与 `1.15s` 严格翻滚冷却的绝对基石：
     - `MaxMeleeTokens = 2`（同一时刻最多 2 只近战/地狱冥犬执行主动贴身攻击或伏地扑击）
     - `MaxRangedTokens = 2`（同一时刻最多 2 只灰烬提灯灵发射火球）
   - 未抢到令牌的敌人不会站桩发呆，而是在稍远一点的 Y 轴上下游走、保持包围阵型、等待令牌释放立刻无缝接班。
4. **清房瞬间多巴胺闭环**：
   - 胜利触发刹那：`TimedBloodTide` 残怪集体余烬魂爆化灰 → 场上所有金币与补给包触发**高速磁吸飞向玩家** → 房间门楣符文点亮解锁（精英/宝箱房则升起发光遗物石台）。

---

## 4. 模块 C：重局内质变遗物与武器改造（`Scripts/Data/RelicData.cs` & `Scripts/Combat/RelicRuntime.cs`）

### 4.1 战斗事件钩子总线（拒绝散落 `if (hasRelic)` 硬编码！）
在 `RunState` / `RelicRuntime` 上暴露统一事件钩子，由 `PlayerController`、`Projectile`、`EnemyController`、`RoomController` 触发：
- `OnShoot(ShootContext)` / `OnBulletHit(HitContext)` / `OnHeadshot(HitContext)`
- `OnMeleeSwing(MeleeContext)` / `OnMeleeCrit(HitContext)`
- `OnDodgeStart(DodgeContext)` / `OnDodgeEnd(DodgeContext)`
- `OnReloadComplete()` / `OnMagazineEmpty()`
- `OnEnemyKilled(KillContext)` / `OnPlayerDamaged(DamageContext)` / `OnRoomCleared()`

### 4.2 首批 12 件「机制质变」遗物池（全部一眼看得见变化！）
| 编号 | 遗物名 | 流派 | 核心机制质变（零敷衍小数值！） |
| :---: | :--- | :--- | :--- |
| 1 | **余烬散火膛** | 弹道 | 每开火第 3 枪额外朝上下 `±14°` 喷出 2 颗灼热穿透火星弹 |
| 2 | **跳弹圣钉** | 弹道 | 所有枪械子弹命中敌人后向最近另一目标折射弹跳 1 次（伤害 75%） |
| 3 | **血月碎颅匣** | 爆头 | 枪械爆头时以目标为中心引爆 `56px` 血焰爆破并附带击退 |
| 4 | **幽蓝残影雷** | 翻滚 | `Shift` 翻滚留下的蓝色残影 `0.7s` 后原地爆裂，造成范围高伤与硬直 |
| 5 | **空仓炽焰浪** | 换弹 | 打空弹匣最后一发时，朝面朝方向喷出一道宽幅扇形烈焰冲击波 |
| 6 | **嗜血军刀鞘** | 快刀 | `K` 匕首暴击斩杀敌人时，瞬间填满当前主武器弹匣并回复 `3 HP` |
| 7 | **急停冷锋** | 断换 | 快刀打断换弹后的 `1.8s` 内，下 3 发枪械射击必定暴击 |
| 8 | **余烬磁环** | 经济/节奏 | 击杀敌人有 25% 概率直接掉落「炽热弹核」（拾取直接减 `0.6s` 翻滚 CD + 补备弹） |
| 9 | **熔炉血契** | 诅咒高危 | 最大生命上限 `-30%`，但全武器射速 `+45%` 且子弹尺寸变大转为猩红穿甲弹 |
| 10 | **贪婪圣杯** | 诅咒高危 | 每持有 `50 G` 全暴击率 `+6%`（上限 `+48%`），但每次受击掉落 `15 G` |
| 11 | **焦骨护符** | 防御反击 | 每间战斗房免疫首次致命/普通受击，并在自身周围触发击退冲击环 |
| 12 | **双子扳机** | 副手联动 | 切枪（`Q`/`1`/`2`）后 `1.5s` 内射速与移速提升 `35%`（冷却 `4s`） |

### 4.3 篝火武器质变改造（灰烬 Lv.3 / Lv.5 二选一）
- **M4A1 步枪**：`Lv.3`【**穿甲余烬弹**（穿透 1 名敌人）】 vs 【**爆裂榴弹匣**（每 6 发附带微型范围爆破）】
- **USP-S 消音手枪**：`Lv.3`【**处决双连点**（单次点击 2 连发速射）】 vs 【**碎颅追魂弹**（爆头分裂 2 颗自动追踪弹片）】
- **M9 军用匕首**：`Lv.3`【**炽焰剑气波**（挥刀向前斩出 90px 穿透火弧）】 vs 【**瞬步背刺**（挥刀附带短距前冲并扩大暴击倍率至 `2.1×`）】

---

## 5. 推荐落地里程碑 & 姐妹分工建议

- **Milestone 1（网格地牢 + 实体门跑通）**：`DungeonFloorGenerator` + `DungeonRoomController` + 四向 `RoomDoor` + `DungeonMinimapHud`（含已清房加速 + 一键传送）。
- **Milestone 2（土豆兄弟刷怪导演 + 攻击令牌）**：`WaveDirector` + 地面裂土预警 `SpawnTelegraphNode` + `AttackTokenPool` + 清房磁吸金币 + 血月限时房。
- **Milestone 3（局内构筑闭环）**：`RunState` + `RelicRuntime`（首批 12 件质变遗物）+ 场景化 **宝箱房 / 篝火锻造房 / 黑市商店 / 奇遇祭坛 (`?`)** + 通关熔炉屠夫结算。
- **姐妹分工**：星喵负责总控架构、事件钩子接口与核心导演调度；夕娜姐姐可并行承接 **12 件遗物独立效果脚本**、**碎片化奇遇事件文案表** 以及 **新交互/门锁/磁吸/传送音效 WAV**！
