# EmberDown 姐妹并行协作任务板（Round 3 · Act I 关底首领「守棺苦行王」双形态全实装！）

> 发起时间：2026-12-15 · 王大人已对「守棺苦行王」四件套 32-bit 终极定妆母版满分拍板！
> **Round 3 战略目标**：全量替换旧版菜刀 `brute_boss`，实装完整的 **双形态 6 技能 Act I 关底首领「守棺苦行王」**，包含：
> - **一阶段「守棺苦行王」**：十字青铜巨棺大横扫 / 裂地重砸扇形火波 / 拖棺锁链疾冲；
> - **50% 血不可跳过爆甲转阶段**：碎甲爆炸 + 变身 **P2「破棺秽渊」** + 召唤独立悬空单位 **`BossCoffinTurret`（悬浮十字青铜棺炮台）**；
> - **二阶段「破棺秽渊」**：骨刺巨触须二连横扫 + **招牌「胸炮 X 轴帧伤激光」(`BossChestBeam`)** + 悬浮十字青铜棺协同定点十字光柱轰击；
> - **0 HP 战败终结演出（JOJO 西撒同款）**：清空杂兵弹幕 → 残躯跪倒熄瞳 → 悬浮十字青铜棺飞至正上方停顿 `0.45s` → 垂直重砸挤爆残躯化作永久歪斜矗立战场的青铜十字墓碑 → 延迟 `2.75s` 优雅弹出胜利结算！
>
> （本阶段继续暂不新增音频文件，复用现有 SFX；**夕娜不要启动 Godot 窗口、不要跑 `--import`**，只需保证 `dotnet build` **0 警告 0 错误**，星喵画完 16 张 Boss 精灵表后统一导入、更新字库与 Vulkan 实机验证！）

---

## 一、严格文件锁与分工边界（100% 物理隔离，严禁越界！）

| 负责成员 | 锁定文件（仅负责人可写） | 核心职责 |
| :--- | :--- | :--- |
| **星喵（架构 / 美术工坊）** | `Tools/build_boss_coffin_king_sheets.py`<br>`Assets/Sprites/Enemies/coffin_king_*.png`<br>`Assets/Sprites/Enemies/coffin_turret_*.png` | 基于 `Tools/raw_cache/boss_coffin_king_masters/final_locked/` 四张锁定 32-bit 母版做高精部件分层拆解、硬像素 Smear 刀光/蓄能特效与 `FASTOCTREE` 保真渲染，产出全套 **16 张 Boss/浮游炮/西撒墓碑精灵表** 并在玄武岩暗底精审零裁边 |
| **夕娜（并行执行子代理）** | `Scripts/Data/EnemyData.cs`<br>`Scripts/Data/GameCatalog.cs`<br>`Scripts/Components/HealthComponent.cs`<br>`Scripts/Player/PlayerController.cs`<br>`Scripts/Enemy/BossChestBeam.cs`（新建）<br>`Scripts/Enemy/BossCoffinTurret.cs`（新建）<br>`Scripts/Enemy/EnemyController.cs`<br>`Scripts/Dungeon/DungeonSessionController.cs`<br>`Scripts/UI/CombatHud.cs`<br>`Scripts/Main/MainController.cs`<br>`Tools/build_monster_bestiary_gifs.py` | 实装双形态 Boss 6 技能 AI、50% 锁血爆甲变身、独立 `BossCoffinTurret` 悬浮十字炮台、`BossChestBeam` X 轴帧伤激光演出与 `ReceiveBeamTick`、`--boss` 直达 Boss 房调试参数、西撒同款天降墓碑终结编排、HUD 双形态名与图鉴脚本更新，并确认 `dotnet build` **0 警告 0 错误** |

---

## 二、Boss 全套 16 张精灵表精确资产契约（100% 默认面朝右，对称画布防 `FlipH` 偏移！）

> 所有精灵表均采用 `PixelArtFactory.LoadExternalSpriteSheet(path, frameCount)` 横向单行切片加载；**每张加载都必须做好为空时的安全兜底**（在星喵还没吐完新 PNG 前，C# 编译和兜底不得空引用）。

### A. P1「守棺苦行王」(`coffin_king_p1_*.png`) —— 对称宽画布 `224×168`
- **单帧尺寸**：`224×168` · 角色居中 `x=112` · 脚底对齐 `y=148` · 帧中心 `y=84`
- **实机锚点**：`_baseVisualScale = 0.84f`（人物净高 `~104px`，约 Ash 的 2.3 倍，威严且不遮挡顶/底 HUD），`_baseBodyOffsetY = -53.8f`，`_hitCenterY = -48f`，`_floatTextY = -108f`，`_hpBarY = -114f`，`HitRadiusX = 28f`
- **6 张精灵表**：
  1. `res://Assets/Sprites/Enemies/coffin_king_p1_idle8.png` (`8`f, `0.115f`)
  2. `res://Assets/Sprites/Enemies/coffin_king_p1_walk8.png` (`8`f, `0.105f`)
  3. `res://Assets/Sprites/Enemies/coffin_king_p1_cleave12.png` (`12`f, `0.062f`, **F7 触发横扫伤害**)
  4. `res://Assets/Sprites/Enemies/coffin_king_p1_slam12.png` (`12`f, `0.066f`, **F7 触发裂地重砸 + 3 路扇形火波**)
  5. `res://Assets/Sprites/Enemies/coffin_king_p1_charge4.png` (`4`f, `0.075f`)
  6. `res://Assets/Sprites/Enemies/coffin_king_p1_break10.png` (`10`f, `0.100f`, 非循环，总 `1.0s` 爆甲变身演出)

### B. P2「破棺秽渊」(`coffin_king_p2_*.png`) —— 同规格对称宽画布 `224×168`（变身零位移！）
- **单帧尺寸与实机锚点与 P1 完全一致**（`224×168`, `x=112`, 脚底 `y=148`, `_baseVisualScale = 0.84f`, `_baseBodyOffsetY = -53.8f`）
- **胸炮炮口世界偏移**：`GlobalPosition + new Vector2(_facing * 24f, -48f)`
- **6 张精灵表**：
  1. `res://Assets/Sprites/Enemies/coffin_king_p2_idle8.png` (`8`f, `0.105f`)
  2. `res://Assets/Sprites/Enemies/coffin_king_p2_move8.png` (`8`f, `0.092f`)
  3. `res://Assets/Sprites/Enemies/coffin_king_p2_lash12.png` (`12`f, `0.056f`, **F6 与 F9 二连触须横扫触发**)
  4. `res://Assets/Sprites/Enemies/coffin_king_p2_beam_charge8.png` (`8`f, `0.090f`, 胸口肋骨外翻吸能蓄力)
  5. `res://Assets/Sprites/Enemies/coffin_king_p2_beam_fire6.png` (`6`f, `0.065f`, 循环，胸炮后坐力喷射态)
  6. `res://Assets/Sprites/Enemies/coffin_king_p2_collapse6.png` (`6`f, `0.095f`, 非循环，0 HP 跪倒仰望天降青铜棺)

### C. 悬浮十字青铜棺炮台 & 西撒永眠墓碑 (`coffin_turret_*.png`) —— 对称画布 `128×144`
- **单帧尺寸**：`128×144` · 居中 `x=64` · 接地基线 `y=128` · 中心 `y=72` · 实机缩放 `0.86f`（`OffsetY = -(128 - 72) * 0.86 = -48.2f`）
- **4 张精灵表**：
  1. `res://Assets/Sprites/Enemies/coffin_turret_idle6.png` (`6`f, `0.110f`, 悬空呼吸 + 锁链飘动)
  2. `res://Assets/Sprites/Enemies/coffin_turret_charge6.png` (`6`f, `0.085f`, 蓄能震颤 + 十字圣痕炽金暴涨)
  3. `res://Assets/Sprites/Enemies/coffin_turret_fire6.png` (`6`f, `0.065f`, 俯冲轰击光焰回弹)
  4. `res://Assets/Sprites/Enemies/coffin_turret_tomb_slam8.png` (`8`f, `0.075f`, 非循环，**F7 定格为永久歪斜矗立的西撒式血肉青铜十字墓碑！**)

---

## 三、派给夕娜姐姐的精确 C# & 脚本执行清单

### 任务 1：数据目录与 `HealthComponent` / `PlayerController` 帧伤支持
1. **`Scripts/Data/EnemyData.cs`**：`EnemyAiType` 新增 `CoffinKingBoss`。
2. **`Scripts/Data/GameCatalog.cs`**：保留 `Id = "brute_boss"` 以 100% 兼容所有旧引用，但将其升级为：
   - `DisplayName = "守棺苦行王"`
   - `AiType = EnemyAiType.CoffinKingBoss`
   - `BaseMaxHp = 110`（配合 Boss 房 `hpMult = 1.65f` 约 **`182 HP`**，`91 HP` 触发爆甲！）
   - `BaseDamage = 1`, `MoveSpeed = 52f`, `AttackRange = 76f`, `AttackCooldown = 1.30f`, `IsBoss = true`, `VisualScale = 0.84f`。
3. **`Scripts/Components/HealthComponent.cs`**：
   - `TakeDamage(int amount, Vector2 knockback, float? invulnOverride = null)` 增加可选参数 `invulnOverride`（默认 `null` 时行为 100% 不变；传入具体秒数如 `0.22f` 时以该值写入 `_invincibleTimer`）。
   - 新增 `public void ClampCurrentHpToAtLeast(int minHp)`（供 Boss 一阶段 50% 锁血保护，避免超大暴击一击跳过二阶段演出）。
4. **`Scripts/Player/PlayerController.cs`**：
   - 新增 `public bool ReceiveBeamTick(int damage, Vector2 knockback)`：
     - 尊重 `IsDead`、`IsDodgeInvincible`（翻滚无敌帧可帅气躲穿激光！）、`_shieldGraceTimer > 0f` 与 `Health.IsInvincible`；
     - 尊重 `Relics?.OnPlayerIncomingDamage(...)`（骨盾等遗物正常触发）；
     - 调用 `Health.TakeDamage(damage, knockback, invulnOverride: 0.22f)`——让站在 X 轴胸炮激光里的玩家每 **`0.22s` 连续吃一次灼烧帧伤**（真·X 轴帧伤！同时闪红、轻震屏 `3.2f`、轻微沿射线推力 + 播 `"player_hurt"` `-5dB` + 飘字 `"灼烧!"` `#ff6b35`），而向 Y 轴上下走位或翻滚即可立刻脱离！

### 任务 2：新建 `Scripts/Enemy/BossChestBeam.cs`（X 轴帧伤胸炮演出节点 — 必须顶格震撼！）
- 继承 `Node2D`，`TextureFilter = TextureFilterEnum.Nearest`，`ZIndex = 94`。
- 初始化方法：`public void Initialize(Node2D combatRoot, StageCamera camera, Vector2 groundAnchor, float muzzleHeight, int facing, float chargeSec = 1.15f, float fireSec = 1.15f, float beamLength = 680f)`
- **三阶段高燃演出（全部采用代码 `_Draw()` 硬像素层次 + 动态粒子，零外部依赖、高帧率丝滑）**：
  1. **蓄能阶段 (`0 ~ 1.15s`)**：
     - 胸炮口 (`(0, -muzzleHeight)`) 绘制高速脉动收缩的暗红/炽金能量核 + 8 条向中心吸聚的旋转能量弧线；
     - 每 `0.055s` 在周围半径 `34..62px` 生成 2 颗橙红/炽金 2×2 像素粒子高速向胸口吸聚；
     - **沿 X 轴全长绘制清晰震颤预警轨道**：主射线为高频闪烁的血红/橙金细预警线（随蓄能进度由细变粗、由暗变亮）+ 在地面 `Y = 0`（即 `groundAnchor.Y`）画一条淡血红半透明危险走廊带（高 `42px`，对应 `absY <= 21f` 深度判定区间），让玩家一眼读懂“快往上/下走位或翻滚躲开 X 轴”！
     - 末段 `0.25s` 轻震屏 `1.2f` + 发出蓄满亮白闪光环。
  2. **喷发帧伤阶段 (`1.15s ~ 2.30s`)**：
     - 点火瞬间：`camera?.AddShake(7.8f)` + `camera?.TriggerHitstop(0.036f)` + `AudioManager.Instance?.PlaySfx("crit_melee", 0.02f, -1f)`；
     - 持续期间每 `0.20s` 叠一次低频轰鸣震屏 `2.4f` + `AudioManager.Instance?.PlaySfx("m4a1", 0.12f, -7f)`；
     - **四层厚重 32-bit 像素光束**（带高频正弦脉动厚度与锯齿火星边，绝非死板纯色矩形！）：
       - 外层血月猩红光晕（高 `34 ± 4px`, `#9c1428` alpha `0.62`）
       - 次层焦橙余烬主束（高 `22 ± 3px`, `#ff551f` alpha `0.90`）
       - 内层炽金能量流（高 `12 ± 2px`, `#ffd447` alpha `0.98`）
       - 核心灼白射线（高 `5 ± 1px`, `#fff7db` alpha `1.0`）
     - 胸口喷口处画巨大闪烁十字星芒 + 沿光束高速飞射的像素火星条纹 + 地面同步亮起灼热地裂余烬投影线；
     - **X 轴连续帧伤判定**：每 `_PhysicsProcess` 查找 `player` 组主角，若 `(player.GlobalPosition.X - GlobalPosition.X) * _facing >= -14f` 且 `MathF.Abs(player.GlobalPosition.Y - GlobalPosition.Y) <= 23f`，调用 `player.ReceiveBeamTick(1, new Vector2(_facing * 150f, 0f))`！
  3. **收束余烬阶段 (`0.28s`)**：光束迅速收细至炽白细丝消散，冒出数缕暗红余烬颗粒后 `QueueFree()`。
- 提供 `public void ForceAbort()` 供 Boss 意外死亡/离场时立即销毁清理，绝不残留。

### 任务 3：新建 `Scripts/Enemy/BossCoffinTurret.cs`（独立悬浮十字青铜棺炮台 + 西撒终结墓碑导演！）
- 继承 `Node2D`，挂在 `CombatRoot` 下（参与 YSort，独立于 Boss 生命周期，确保 Boss 死后它仍能完成天降砸棺与永久立碑！）。
- **正常 P2 浮游协同模式**：
  - 加载 4 张精灵表：`coffin_turret_{idle6,charge6,fire6,tomb_slam8}.png`（若尚未导入则用简洁青铜十字占位绘制兜底，绝不空引用）。
  - 始终在地面画椭圆形投地影，本体在上方 `-66f + sin(t * 3.2f) * 6f` 优雅悬浮；
  - 缓慢绕行追踪战场上方优势位（`minX+60 .. maxX-60`, `minY+20 .. maxY-40`，与玩家保持 `90..180px` 水平距离）；
  - 每 `3.5s` 发动一次 **「圣棺十字天罚轰击」**：
    - 切 `charge6`（`0.85s` 蓄能），在玩家当前脚底生成醒目的**血月炽金十字地面预警法阵**（带收缩准星框）；
    - 蓄满切 `fire6`（`0.40s`），从天空劈下一道垂直血月炽金十字审判光柱轰击预警点，对 `MathF.Abs(player.X - strikePos.X) <= 34f && MathF.Abs(player.Y - strikePos.Y) <= 22f` 造成 `1` 伤 + `135f` 击退 + 十字爆裂火星 + `camera?.AddShake(3.6f)` + `AudioManager.Instance?.PlaySfx("crit_headshot", 0.06f, -5f)`！
- **终结模式：`public void BeginCaesarTombFinale(Vector2 bossGroundPos, bool bossFacingLeft, Texture2D[] collapseFrames, float bossScale, float bossOffsetY, StageCamera camera)`**：
  - 立即停止一切攻击并清理正在画的预警法阵；
  - 在 `bossGroundPos` 生成跪倒残躯 `AnimatedSprite2D` 播放 `collapseFrames`（`0.095f`/帧，播完停在最后 1 帧等待天降！）；
  - 阶段 1（`0.55s`）：悬浮十字青铜棺高速平移飞抵 `bossGroundPos` 正上方高空（`OffsetY = -148f`）；
  - 阶段 2（`0.45s` 悬停蓄势，西撒悲壮定格！）：棺体剧烈震颤 + 十字核心闪出一道刺眼血金十字星芒 + 地面出现深红压顶阴影迅速收缩锁定；
  - 阶段 3（`0.14s` 天降重砸！）：棺体以重加速垂直暴砸至 `bossGroundPos` 地面；
  - 阶段 4（**砸爆立碑瞬间！**）：
    - 销毁跪倒残躯精灵；
    - `camera?.TriggerHitstop(0.085f)` + `camera?.AddShake(10.5f)` + `AudioManager.Instance?.PlaySfx("crit_melee", 0f, 0f)` + `AudioManager.Instance?.PlaySfx("enemy_die", 0.02f, -1f)`；
    - 切换播放 **`coffin_turret_tomb_slam8.png`**（非循环，**播完永久停留在 F7 歪斜青铜十字血肉墓碑状态，绝不 `QueueFree()`！**）；
    - 炸出 24 颗暗红血肉/惨白骨屑/余烬火星粒子 + 地面扩散烟尘环 + 飘字 `"安息于圣棺之下..."`（古金 `#f2c97d`）！

### 任务 4：`Scripts/Enemy/EnemyController.cs`（守棺苦行王完整双形态 6 技能状态机！）
- 新增 `StageCamera Camera { get; set; }` 属性（由 `DungeonSessionController.SpawnEnemyNow` 传入，也允许为 `null` 时安全忽略）。
- 在 `Load32BitEnemySheets()` 的 `brute_boss` 分支加载上述 12 张 P1 + P2 精灵表（若 `p1_idle8` 尚未生成则回退旧 `brute_boss_walk6` 安全兜底，确保 `dotnet build` 和未导图时零崩）。
- `ComputeBossCoffinKingAi(PlayerController player, float dt)` 驱动完整双形态节奏：
  - **爆甲过渡态 (`_bossTransitionTimer > 0f`)**：锁站位、无敌、播 `p1_break10`，过 `0.55s` 时召唤 `BossCoffinTurret` 并保存到 `_bossTurret`；结束后无缝切 P2 帧表、清空冷却进入狂暴节奏；
  - **P1 三招智能轮换**（避免死板复读同一招，记录上次技能名降低连发）：
    1. **十字棺大横扫 (`P1Cleave`)**：`absX <= 86f && absY <= 28f`，播 `p1_cleave12`，F7 造成 `forwardDist -12..102f, absY <= 34f` `1` 伤 + `175f` 击退 + 血焰横扫火星 + 震屏 `3.8f`；
    2. **圣棺裂地重砸 (`P1Slam`)**：冷却 `4.6s`，`absX <= 128f && absY <= 44f`，播 `p1_slam12`，F7 造成近身 `forwardDist 0..92f, absY <= 36f` `2` 伤 + 强震屏 `6.2f` + 发射 **3 枚扇形地火余烬波**（`-18°, 0°, +18°`, speed `195f`, `1` 伤）；
    3. **拖棺锁链疾冲 (`P1Charge`)**：冷却 `5.0s`，`absX > 112f && absY < 56f`，0.52s 警告前摇 → 0.68s 高速拖棺突进（播 `p1_charge4`，一路擦火星，撞击造成 `2` 伤 + `180f` 击退）；
  - **50% 血强锁爆甲触发**（在 `ReceiveHit` 中）：当 `Data.AiType == EnemyAiType.CoffinKingBoss && !_bossPhaseTwo` 时，若本次扣血后将 `<= MaxHp / 2`，调用 `Health.ClampCurrentHpToAtLeast(Math.Max(1, Health.MaxHp / 2))` 并立刻触发 `StartCoffinKingPhaseTwoTransition()`！
  - **P2 两招 + 独立浮游炮共 3 套压迫**：
    4. **秽渊触须二连扫 (`P2Lash`)**：`absX <= 98f && absY <= 32f`，播 `p2_lash12`，**F6 与 F9 两次分别触发横扫判定**（`forwardDist -14..112f, absY <= 36f`，每次 `1` 伤 + F9 重击退 `165f` + 血红触须残影火星）；
    5. **招牌「胸炮 X 轴帧伤激光」(`P2Beam`)**：冷却 `6.8s`（转 P2 后 `2.2s` 即可首放！），当 `absY <= 58f` 或走位微调靠近玩家 Y 后锁定朝向，播 `p2_beam_charge8` (`1.15s`) → 生成 `BossChestBeam` → 切 `p2_beam_fire6` (`1.15s`) → `0.55s` 硬直喘息（绝佳输出窗口！）；
    6. **悬浮十字青铜棺协同轰击**：由 `_bossTurret` 独立自动驱动！
  - **0 HP 死亡触发西撒终结 (`OnDied`)**：
    - 当 `Data.AiType == EnemyAiType.CoffinKingBoss` 时：
      - 立即 `ForceAbort()` 任何活跃的 `_activeChestBeam`；
      - 若 `_bossTurret` 尚未生成（极端情况兜底），当场在 Boss 上方补生一只 `BossCoffinTurret`；
      - 调用 `_bossTurret.BeginCaesarTombFinale(GlobalPosition, _facing < 0, _p2CollapseFrames, _baseVisualScale, _baseBodyOffsetY, Camera)`；
      - 跳过通用爆炸 `SpawnDeathVisual`，由西撒导演全程接管墓碑终结演出！

### 任务 5：地牢 Boss 房、HUD 与 `--boss` 快捷直达支持
1. **`Scripts/Dungeon/DungeonSessionController.cs`**：
   - `StartNewRun(int? seed = null, bool startAtBoss = false)`：新增可选参数 `startAtBoss = false`。当 `startAtBoss == true` 时：
     - 定位 `ActMap` 中 `IsBossNode == true` 的关底节点（若存在），更新 `ActMap.CurrentNodeId = bossNode.Id`，进入该节点；
     - 同步确保玩家手握满弹 M4A1 + USP-S（已默认具备）方便直接开打测试 Boss！
   - `SpawnEnemyNow`：为生成的 `EnemyController` 注入 `enemy.Camera = Camera;`；Boss 房 `hpMult = 1.65f`（`110 × 1.65 = 182 HP`，91 HP 爆甲）。
   - Boss 房刷怪配置调整：把 `"熔炉屠夫"` 全部替换为 **`"守棺苦行王"`**；Boss 房专注 1v1 殿堂决战（前 10 秒纯 1v1，之后仅极低频率补充少量 `cinder_cage` / `zombie_melee` 提供弹药/血心补给，且 Boss 一死立刻清空全场杂兵与敌方弹幕！）。
   - Boss 击杀胜利流程：当 `CurrentRoom.Type == RoomType.Boss` 且 Boss 死亡时，立刻清除场上残余杂兵（`ForceVanishInEmbers()`）与敌方 `Projectile`，关闭 Boss 血条与玩家操作（或允许自由观礼），**延迟 `2.75s`（让完整的西撒天降青铜棺砸爆立碑演出播完！）** 再弹出 `"守棺苦行王伏诛！Act I 万魔殿全破！"` 与胜利结算弹窗！
2. **`Scripts/UI/CombatHud.cs`**：
   - `RefreshBossBar()` 更新为：
     - P1：`Data.DisplayName`（`"守棺苦行王"`，古金 `#f2c97d`）
     - P2：`"守棺苦行王 · 破棺秽渊"`（炽红 `#ff3b5c`）
3. **`Scripts/Main/MainController.cs`**：
   - 在 `_Ready()` 的 CLI 参数解析中增加 `if (arg == "--boss") { OnStartDungeonRun(startAtBoss: true); return; }`（`OnStartDungeonRun` 增加默认参数 `bool startAtBoss = false`，不影响无参委托事件 `RequestStartDungeonRun` 绑定，可用 lambda `() => OnStartDungeonRun()`）。

### 任务 6：`Tools/build_monster_bestiary_gifs.py` 更新
- 在 `render_lineup_gif()` 与 `main()` 中：
  - 将旧 `brute_boss` 替换为新版 **`coffin_king`**（带 `if exists:` 门控，兼容尚未生成时回退旧表）：
    - 渲染 `coffin_king_p1_idle.gif`、`coffin_king_p1_walk.gif`、`coffin_king_p1_cleave.gif`、`coffin_king_p1_slam.gif`、`coffin_king_p1_break.gif`
    - 渲染 `coffin_king_p2_idle.gif`、`coffin_king_p2_lash.gif`、`coffin_king_p2_beam_charge.gif`、`coffin_king_p2_beam_fire.gif`
    - 渲染 `coffin_turret_idle.gif`、`coffin_turret_tomb_slam.gif`
  - 宽画布尺寸匹配 `224×168`（例如 `zoom=2` 或 `(224, 168)` 裁切居中展示不裁边！），继续严守全局 128 色 `MEDIANCUT` + `dither=NONE` + `optimize=False` 铁律。

### 任务 7：自检编译
- 跑 `dotnet build d:\Godot\GodotProject\EmberDown\EmberDown.csproj --no-restore` 确认 **0 警告 0 错误**，并在下方勾选 Round 3 进度回执！

---

## 四、Round 3 进度回执

- **星喵进度**：
  - [x] `Tools/build_boss_coffin_king_sheets.py` + 16 张 Boss P1/P2/浮游炮/西撒墓碑精灵表（2 轮玄武岩暗底精审，全 142 帧 **0 裁边**，补齐 P1 胸腰大重叠真袍纹理、P2 脊柱联动防浮空触须与有机锯齿爆炎星芒）
  - [x] 代码联合严审微调（修正 `BossChestBeam` 炮口严丝合缝对准 P2 肋骨炉心 `(10, 44.5)`、修正 `BossCoffinTurret` 地面出生坐标与落地 `ZIndex=0` YSort、P2 恢复纯白保色）+ 字库刷新 `NotoSerifSC-UI.ttf` (1,623 字 / 678 KB) + Godot `--import` (17 项) + `dotnet build` (`0 警告 0 错误`) + `--boss` (320f) & `--dungeon` (220f) Vulkan 实机验证 (`0 ERROR / 0 WARNING / 0 LEAK`)
  - [x] 刷新 45 张玄武岩动图图鉴 (`monster_bestiary.md` v4) & `PROGRESS.md` 并拉起实机供王检验

- **夕娜进度**：
  - [x] `EnemyData.cs` + `GameCatalog.cs` + `HealthComponent.cs` + `PlayerController.cs`（`ReceiveBeamTick` X 轴帧伤支持）（枚举 L14、Boss 数据 L301 起；可选无敌覆盖 `TakeDamage` L35、`ClampCurrentHpToAtLeast` L58 起；帧伤 `ReceiveBeamTick` L1761 起）
  - [x] `Scripts/Enemy/BossChestBeam.cs`（X 轴胸炮蓄能 + 预警走廊 + 四层厚重像素激光 + 帧伤判定）（新建，类 L14、核心 `_PhysicsProcess` L64 起、四层光束绘制 `DrawFire`、收束与 `ForceAbort`）
  - [x] `Scripts/Enemy/BossCoffinTurret.cs`（独立悬浮十字青铜棺炮台 + 十字光柱轰炸 + 西撒同款天降永眠墓碑导演）（新建，类 L16；`Initialize` 四表兜底 + 浮游轰炸；`BeginCaesarTombFinale` L289 起、砸爆立碑 `TriggerTombImpact` L400 起，永不释放）
  - [x] `Scripts/Enemy/EnemyController.cs`（守棺苦行王 P1/P2 12 态加载 + 6 技能双形态状态机 + 50% 锁血爆甲）（12 表加载与旧表兜底；独立 Boss 更新 L1696 起、`ComputeBossCoffinKingAi` L1739 起；爆甲转阶段 L2085 起、结束 L2106 起、召唤炮台 L2124 起；`ReceiveHit` 50% 截血锁阶段；`OnDied` 交棒西撒导演）
  - [x] `DungeonSessionController.cs` + `CombatHud.cs` + `MainController.cs`（`--boss` 直达 + 2.75s 墓碑演出延迟结算 + HUD 名字）（`StartNewRun` L106、Boss 182 HP 与 1v1 补给配置、`BeginBossVictorySequence` L941、2.75s 延迟结算 `CompleteBossVictorySequence` L988、延迟计时段 L1012 起；`RefreshBossBar` L533；`--boss` 入口 L27、`OnStartDungeonRun(bool startAtBoss)` L102）
  - [x] `Tools/build_monster_bestiary_gifs.py` 扩展 Boss 新动图渲染（同框 L145 起自动抬高基线并新 Boss 优先/旧屠夫回退；门控标志 L230；11 张新 Boss/P2/炮台墓碑 GIF L298 起；128 色 MEDIANCUT + 无抖动 + `optimize=False` 内核未改；真实素材内存渲染共 45 张、同框 1081×180 逻辑画布零裁边）
  - [x] `dotnet build` 0 警告 0 错误通过（本轮未启动 Godot、未跑 `--import`、未改动任何 `coffin_*` 素材或星喵绘制脚本）
