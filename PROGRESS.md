# EmberDown 开发进度、架构约定与未来规划总档案

> 最后更新：2026-12-10 · 引擎：Godot 4.5.1 (.NET / C#, `net8.0`) · 分辨率：`640×360` 逻辑画布（`canvas_items` 缩放 + `Nearest` 硬像素与 2D 像素吸附，默认窗口 `1280×720`，`F11` 全屏）
> 项目路径：`d:\Godot\GodotProject\EmberDown` · 姐妹协作：星喵（架构/主程/管线）+ 夕娜（音频/协同实现）

---

## 1. 游戏定位、审美红线与核心设计蓝图

### 1.1 核心定位
- 原创暗黑哥特 32-bit 像素风 **2.5D 硬核动作肉鸽**（纯原创 IP）：
  - **局内推图模式（2026-12-09 最终定案！）**：**《以撒的结合》实体门网格地牢 × 《土豆兄弟》并行刷怪轨道引擎 × 重局内机制质变 Build**（详见架构蓝图 [DESIGN_ACT1_DUNGEON.md](file:///d:/Godot/GodotProject/EmberDown/DESIGN_ACT1_DUNGEON.md)）：
    - 每幕生成 9～11 间连通网格房（起始 / 普通清剿 / 血月限时潮汐 / 精英 / 金色遗物宝箱 / 篝火锻造 / 黑市商人 / `?` 碎片奇遇 / 隐藏裂缝 / Boss 房），玩家直接推开四向实体哥特大门切换房间；已清房移速 +35% 并支持小地图一键传送零拖沓。
    - 单房采用多条并行刷怪轨道 + `0.85s` 地面裂土法阵预警（踩中自动挪位）+ 全局 `2 近战 / 2 远程` 攻击令牌池，清房全图金币磁吸。
  - **三章大地图规划（但丁《神曲》逆向升天视觉反差）**：
    1. **Act I · 地狱（血月冥墓）**：复用现有 2.5D 血月墓道，深猩血月 + 黑曜冷石 + 余烬，关底 Boss **熔炉屠夫**。
    2. **Act II · 炼狱（灰烬人间）**：灰雾残垣 / 废弃修道院，冷银灰雾 + 锈铁古铜。
    3. **Act III · 天堂（苍白圣辉）**：与地狱形成极致视觉反差——洁白大理石回廊 + 冷冽圣辉 + 堕落炽天使。
- **审美与叙事铁律（重要！）**：
  - **极简克制**：角色命名追求简约高级（**「灰烬」**、**「剑士」**，不做中二堆砌）；UI 绝不喧宾夺主（选人页对标《杀戮尖塔 2》全屏伪动态海报 + 左侧通透暗卡；战斗页彻底去除底部武器大框，采用脚下贴身弹药/冷却微条 + 头顶切枪浮名）。
  - **碎片化叙事与《神曲》神谕奇遇范式（2026-12-10 灵感定调！）**：**禁止在主界面或选人页大段铺陈世界观口号**，把世界观与故事线自然藏进局内**奇遇事件、遗物短语、怪物与场景细节**中。局内 `?` 奇遇房与章节过场采用 **「《神曲》公版原文短诗（1～2 行神谕 + 极淡原版意语暗纹） × `flat-color-v3` 扁平宗教感对应插画 × 紧扣诗意隐喻的机制强化/抉择」** 三位一体结构，Act I / II / III 严格分别取材《地狱篇 / 炼狱篇 / 天堂篇》（如地狱之门「舍弃希望」、第七歌贪婪「紧攥 vs 挥霍」、末章「重见群星 `stelle`」）。

### 1.2 统一角色武装架构与操作
- **统一三槽武装 + 专属闪避**：每名角色固定拥有 **主武器 + 副武器 + 特殊武器（`K`/右键瞬发）+ 专属闪避（`Shift`/`Space`）**；武器不再靠刷图购买，而是在局内**篝火锻造升级**，升级提升数值并在关键等级（如 Lv.3 / Lv.5）解锁**特殊质变改造**！
- **基础操作**：
  - `WASD` / 方向键：2.5D 8 方向移动（脚底原点 `Y-Sort`）。
  - `J` / 鼠标左键：主/副武器攻击（按住射击锁定朝向，支持风筝走射）。
  - `K` / 鼠标右键：特殊武器（如 M9 匕首，零消耗、高击退、可瞬间打断换弹）。
  - `Shift` / `Space`：角色专属战术闪避（严格无敌帧 + 严格冷却，绝不纵容连滚骗无敌）。
  - `R`：换弹 · `Q` / `1` / `2`：切换主/副武器 · `F11`：全屏切换。
- **规划角色阵容（4 槽位）**：
  1. **灰烬**（已可玩 · 均衡全能，新人之友）：主 **M4A1 步枪** / 副 **USP-S 消音手枪**（无限备弹高爆头）/ 特 **M9 军用匕首**（35% 暴击 `1.6×`）/ 闪避 **战术翻滚**（`0.34s` / 前 `0.195s` 无敌 / `1.15s` 冷却）。
  2. **剑士**（规划中 · 高机动近战爆发女剑客）：主 **长剑** / 副 **投刃** / 特 **居合斩** / 闪避 **疾影滑步**。
  3. **槽位 3 & 4**：预留 `???` 封印槽位。

---

## 2. 当前完成度总览（均已 0 警告 0 错误编译并实机验证）

| 模块 | 完成度 | 关键路径与核心特性 |
| :--- | :---: | :--- |
| **工程骨架与数据存档** | 100% | `project.godot`、`EmberDown.csproj`、`Scenes/Main/Main.tscn`、`Scripts/Main/MainController.cs`（支持 `-- --stage=N` 直进关卡 + `F11` 全屏）、`Scripts/Data/{CharacterData,GunData,MeleeData,EnemyData,StageData,PlayerSaveData,GameCatalog}.cs`、`Scripts/Autoloads/GameManager.cs` |
| **32-bit 自机双层挂点与战术翻滚** | 100% | `Scripts/Player/PlayerController.cs` + `Assets/Sprites/Player/Rig/`：素体（`hero_body_idle6.png` 6 帧、`hero_body_run8.png` 8 帧、`hero_body_roll6.png` 6 帧战术翻滚）+ 肩膀挂点（`arm_pistol.png`、`arm_m4a1.png`、`arm_knife_slash_3f.png`），含后坐、换弹压枪、快刀断换、`Shift` 战术翻滚（`0.34s` 非等距帧率 + `0.195s` 严格无敌可滚穿弹幕 + `1.15s` 冷却 + 残影 + 起落尘烟）与贴身脚下弹药/换弹/冷却微条 + 头顶切枪名 |
| **极简主菜单、选人界面、字体与暂停菜单** | 100% | `Scripts/UI/{TitleScreenUi,CharacterSelectUi,GothicUiTheme,CombatHud,PauseOverlay}.cs`：全屏哥特极简主菜单（`Cinzel Bold` 雕版大标题 + 血月燃烧火盆/支持热插拔 `poster_title.png` + `Assets/Audio/Music/title_bgm.{ogg\|wav\|mp3}` BGM 自动循环淡入 + 内嵌音量滑块）→ 杀戮尖塔 2 风选人界面（已实装 **灰烬 `poster_ash.png`** 与 **剑士 `poster_swordsman.png`** 实体丙烯海报 + 原生分辨率 UV 呼吸/披风微风着色器 + 双层加色发光余烬/星尘粒子）+ 全局升级 **霞鹜文楷 Medium + Cinzel Bold**（像素符号 Fallback）；战斗 HUD 彻底去底部大框；`Esc` 随时呼出暂停菜单 |
| **72×36 军械图鉴与角色徽章图标** | 100% | `Assets/Sprites/UI/{icon_knife,icon_pistol,icon_m4a1,icon_hero_avatar,icon_char_swordsman,icon_char_locked,icon_char_swordsman_w1~3}.png`（工具 `Tools/build_weapon_art.py` & `Tools/build_char_select_icons.py`） |
| **Act I 血月墓道 & 2.5D 庭院环境** | 100% | `Scripts/Combat/CemeteryEnvironment.cs` + `Assets/Sprites/Environment/Cemetery/`：Godot 4.5 `Parallax2D` 血月/群山/荒冢 3 层视差、2.5D 裂纹墓道、哥特石像/枯树/墓碑、离线烘焙 `brazier_flame.res` 火焰 + 摇曳 `PointLight2D` + 飘浮余烬；新增 `BuildCourtyard` 宽阔庭院模式（纵向走位拓宽至 `212px`，自然石壁取代弹出铁栏杆） |
| **以撒式网格地牢与刷怪导演（Milestone 1）** | 100% | `Scripts/Dungeon/{DungeonTypes,DungeonFloorGenerator,DungeonSessionController,RoomDoor,SpawnTelegraph}.cs` + `Scripts/UI/DungeonMinimapHud.cs`：`5×5` 网格 10 间连通房、四向实体哥特门、跨房血量/弹药/金币继承、已清房 `+35%` 移速 + `Tab` 小地图一键传送、`0.85s` 地面红叉裂土预警、并行轨道刷怪、32s 血月限时割草、清房全图金币磁吸、篝火/金宝箱/黑市/血月石碑 `E` 键实景交互 |
| **32-bit 敌人美术与动画** | 100% | `Scripts/Enemy/EnemyController.cs` + `Assets/Sprites/Enemies/`（8 张 32-bit 精灵表，工具 `Tools/build_enemies_cc0.py` & `Tools/build_brute_boss.py`）：<br>· **焦炭骸骨 (`zombie_melee`)**：8 帧行走 + 6 帧破土重生（苍骨+血红残布）<br>· **灰烬提灯灵 (`skeleton_ranged`)**：4 帧飘浮幽魂提灯人（火球从灯笼高度射出）<br>· **地狱冥犬 (`hell_hound`)**：4 帧黑曜余烬奔跑 + 伏地蓄力低空高速扑击 AI (`FastPouncer`)，已编入 1-1 / 1-2 战区波次<br>· **熔炉屠夫 (`brute_boss`)**：原创 112×96 32-bit 首领（6 帧踏步 + 4 帧熔炉过载蓄力 + 4 帧重装冲锋热浪 + 擦地火星尘烟）<br>· **余烬魂爆死亡 (`enemy_death_5f`)**：5 帧血焰爆散 + 血珠火星（Boss 3 重连爆） |
| **20 通道真枪音频与暴击系统** | 95% | `Scripts/Utils/SfxFactory.cs` + `Scripts/Autoloads/AudioManager.cs` + `Assets/Audio/Sfx/`（32 条 16-bit 44.1kHz PCM WAV）：夕娜精制 USP-S 3 变体与 CS 风爆头 Dink `crit_headshot.wav`、M9 挥砍与专属 `crit_melee.wav`、M4A1 3 变体、独立换弹、战术翻滚 `dodge_roll.wav`、机械/UI 音效 |
| **打击感与离线烘焙 VFX** | 95% | `Scripts/Combat/{StageCamera,Projectile,FloatingText}.cs` + `Assets/Sprites/VFX/{knife_slash_fx,melee_crit_fx}.res`：M9 刀暴击 **50ms 卡肉 + 白金放大刀光 + 28 帧白金星芒冲击环 + 定向猛震 + 怪物压扁 + 1.55× 超级击飞擦地尘烟 + 11 颗重力血珠火星 + 弹性大字 `斩 XX!`**；USP-S/M4A1 开枪**旋转抛壳弹跳彩蛋** + 枪械爆头触发**鎏金十字星芒与 6 颗放射火星环** |
| **Windows 导出管线** | 100% | `export_presets.cfg`（Windows x86_64 Release，内嵌 `.pck` + 自包含 `.NET 8` 运行时，零依赖解压即玩）；全项目严格走 Godot 虚拟文件系统加载 |

---

## 3. 架构铁律与避坑红线（新对话必读！）
1. **导出兼容性铁律**：严禁使用 `ProjectSettings.GlobalizePath("res://...")` 配合 `System.IO.File` / `Directory` 读取游戏内资产！所有贴图、字体、音频必须走 `ResourceLoader` / `Godot.FileAccess` / `Godot.DirAccess`（否则导出 `.pck` 发给别人会丢图丢音效）。
2. **新增音频同步清单**：往 `Assets/Audio/Sfx/` 新增 `.wav` 文件时，**必须同步把文件名加入 `SfxFactory.cs` 的 `KnownWavFiles` 数组**（确保任意导出包 100% 零遗漏加载）。
3. **离线烘焙零卡顿铁律**：绝对不要在游戏运行时挂载未烘焙的 `pixelfx` `PixelFx2D`（首帧会在 CPU 逐帧绘制导致开局卡 3 秒！）。所有 `pixelfx` 特效一律用临时脚本调 `Baker.bake()` + `Baker.save_sprite_frames()` 离线烘成 `Assets/Sprites/VFX/*.res`（`SpriteFrames`），运行时用 `AnimatedSprite2D` 零延迟播放；`export_presets.cfg` 已排除 `addons/pixelfx/*`。
4. **双层挂点防组合爆炸**：新增武器挂点只需 2 张图——① `Assets/Sprites/Player/Rig/arm_<id>.png`（`96×96`，肩膀锚点在中心 `(48, 48)`）；② `Assets/Sprites/UI/icon_<id>.png`（`72×36` 高精军械侧视图）。无需改动通用素体 `hero_body_idle6/run8/roll6`！
5. **编译与工具路径**：
   - Godot 4.5.1 Mono：`D:\Godot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe`（已装 `4.5.1.stable.mono` 官方导出模板）
   - Python（含 PIL / NumPy / SciPy）：`E:\ComfyUI_windows_portable\python_embeded\python.exe`
   - FFmpeg：`C:\Users\ffmpeg-8.1.1-essentials_build\bin\ffmpeg.exe`
   - Aseprite CLI：`D:\Pixel\Aseprite\Aseprite\aseprite.exe`
   - 原始免费开源素材库备份：`d:\Godot\GodotProject\Assets\GothicVaniaCemetery\`、`d:\Godot\GodotProject\Assets\AudioPacks\`、`d:\Godot\GodotProject\Assets\pixelfx-godot\`。
   - 编译前若游戏正在运行请先调 `godot-toolkit_godot:stop_project`；新增图片/音频/`.res` 后必须跑一次无头 `--import`。

---

## 4. 未来分期规划与待办清单（垂直切片推进）

### 待优化 / 后期美术、UI 与音频专项待办（★ 策略定调：核心玩法优先，美术与 UI 留待玩法成型后集中专攻！）
- [x] **主菜单 (`TitleScreenUi.cs`) 广角《神曲》油画底图 + 2.5D 微动态 + 两段式点击归位**：
  - 已新建光辉系专属古典油画风景工作流 `EmberDown_IL_油画风景.json`（`WAI-Nsfw-Illustrious-17` + `ill\画风\oil.safetensors` + `DramaticLightingSlider` + `dpmpp_2m/karras` + `RealESRGAN_x2plus` 超分），并给 `EmberDown_Anima_正式版.json` 加装局内 `?` 奇遇插图 LoRA 槽 `anima-base-1-flat-color-v3.safetensors`（默认 BYPASS）；
  - 已定稿并全屏实装 4A 广角云海圣堂油画 `poster_title.png` + `DepthAnythingV2` 深度图 `poster_title_depth.png` + RGB 动效遮罩 `poster_title_mask.png`，跑通原生 GPU 2.5D 鼠标景深视差、双相火云/云海流动、十字圣光呼吸、熔岩明灭及两段式点击归位状态机。
- [ ] **【后期专项】全游戏 UI 视觉重做 + 专属艺术 Logo 设计（去 AI 线条感！）**：
  - 专门设计独立的 **EmberDown 艺术标题 Logo**，替换当前纯文字临时标题；
  - 系统性重做主菜单与局内全部 UI 组件（彻底去除程序/AI 极简线条风，升级为定制手绘/哥特雕纹质感控件与按钮）；
  - 接入王亲手用合成器制作的主菜单 BGM（`Assets/Audio/Music/title_bgm.ogg/.wav/.mp3`）。

### Phase 1 · Act I 地狱肉鸽完整闭环（下一阶段核心主线！详见 `DESIGN_ACT1_DUNGEON.md`）
- [x] **Milestone 1 · 以撒式实体门网格地牢 + 初代并行刷怪导演 (`DungeonFloorGenerator` + `DungeonSessionController` + `RoomDoor` + `SpawnTelegraph` + `DungeonMinimapHud`)**：
  - Act I `5×5` 网格生成 10 间连通房（起始/普通清剿/血月 32s 潮汐/精英/金宝箱/篝火/黑市商店/暗黑奇遇/熔炉屠夫 Boss），纵向可行走战场从 `172px` 拓宽至 **`212px`**（`WalkY: 126..338`），彻底移除局内封路铁栏杆改用自然古墓石墙与四向发光哥特门；
  - 已清房移速 `+35%` + 右上角极简小地图（`Tab` 展开 + 点击已清房 1 秒余烬瞬移）+ 地面 `0.85s` 暗红裂土法阵预警（踩中自动挪位）+ 清房全图金币磁吸 + 篝火/宝箱/黑市/奇遇 `E` 键实景交互均已跑通！
- [x] **Milestone 2 · 攻击令牌池、动作手感与 Act I 数值平衡 (`AttackTokenPool` + `EnemyController` + `DungeonSessionController`)**：
  - 实装全局 `AttackTokenPool`（同屏严格上限 2 近战/扑击 + 2 远程开火 + 错峰间隔 Stagger + 租约自动回收 + Boss 冲锋期压制普通近战上限，100% 保护 `1.15s` 严格翻滚手感）；
  - 未抢到令牌的近战/冥犬进入侧翼包抄游走阵型，提灯灵沿 Y 轴迂回风筝绝不站桩；焦炭骸骨新增 `0.21s` 利爪前摇、提灯灵新增 `0.28s` 幽紫蓄能前摇，且均支持快刀/暴击重击打断并即时释放令牌；
  - 精英房加入猩红狂化领队（`1.55× HP`、`1.16×` 体型、`1.75×` 掉金）；血月潮汐（`34s`）归零触发全图残怪余烬魂爆化灰 + 震屏 + `35G` 潮汐赏金；关底 **熔炉屠夫** 调校至 `~437 HP` 并新增 `50%` 血量 **「熔炉过载」二阶段狂暴**；
  - *（四向门/宝箱/商店/石碑 32-bit 贴图升级按新策略挪入后期美术专项统一打磨）*。
- [x] **Milestone 3 · 重局内机制质变构筑 & 全盘小数值归一化 (`RelicData` + `DungeonEventData` + `RelicRuntime` + `DungeonChoiceModal` + `CombatHud`)**：
  - **以撒式小数值归一化体系（2026-12-10 拍板落地）**：主角基础血量统一为 **灰烬 `6 HP` / 剑士 `5 HP`**（`CombatHud` 自动切换为分格红心血块 + 焦骨护盾格，`0.65s` 受击保护帧）；常规与精英攻击恒定 **`1` 滴血**，关底熔炉屠夫冲锋 **`2` 滴血**；武装基础伤害 `M4A1 = 2` / `USP-S = 3 (爆头 6)` / `M9 = 4 (暴击 7)`；怪物血量 `地狱冥犬 6` / `灰烬提灯灵 8` / `焦炭骸骨 10` / `熔炉屠夫 100 (50 HP 二阶段过载)`；经济全面归一化至 `1~2 G` 掉金、`5~6 G` 补给、`14~19 G` 遗物，所有数值一眼心算不膨胀！
  - **战斗事件钩子总线 (`RelicRuntime`) + 12 件质变遗物 + 6 项武器改造**：全部机制经由 `OnShoot / OnBulletHit / OnMagazineEmpty / OnMeleeSwing / OnMeleeCrit / OnDodgeStart / OnWeaponSwitched / OnEnemyKilled / OnPlayerIncomingDamage` 统一驱动，内置不重复抽池 + 同流派 **2.6× 命运共鸣槽（Synergy Bias）**；扩展 `Projectile` 原生支持穿透、跳弹圣钉折射、榴弹爆破、追踪弹片与烈焰剑气波；
  - **四大功能房实装（占位块高效呈现，留待后期美术专项替换）**：金色圣坛 & 精英房通关必掉 **3 选 1 遗物**；余烬篝火支持 **休整回 3 HP + 满弹** 或 **余烬铸魂（强化 +1 级并直接解锁二选一武器质变）**；黑市地摊固定缓存 **2 件遗物 + 血瓶 + 弹药箱**；`?` 祭坛轮换 **5 个《神曲》碎片奇遇事件**；`CombatHud` 左上角新增紧凑遗物/改造微标栏（悬停看详情），并预留 `FloorBlueprint` 多层扩展接口（随时一键扩成 `1-1 → 1-2 → 1-3`）。

### Phase 2 · 第二可玩角色「剑士」与战斗体验打磨
- [x] **枪械抛壳彩蛋 + 爆头鎏金火星环 + 地狱冥犬高速扑击 + `Esc` 暂停菜单与持久化音量滑块**。
- [x] **「剑士」顶配 32-bit 定妆原画、6 帧待机与选人头像换血**：已由 `EmberDown_Anima_立绘底图` 生成纯绿幕全身定妆原画 [raw_swordsman.png](file:///d:/Godot/GodotProject/EmberDown/Tools/raw_cache/raw_swordsman.png)，经 [build_swordsman_from_art.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_swordsman_from_art.py) 抠图对齐灰烬身高（`96×96`，脚底 `y=90`），成品产出 6 帧星光披风飘动+横剑寒光待机精灵表 `Assets/Sprites/Player/Showcase/swordsman_idle6_sheet.png` 与 36×36 星银斜面框头像 `Assets/Sprites/UI/icon_char_swordsman.png`！
  - **角色造型定案（2026-12-09 已终审锁定）**：
    - **灰烬 (`ash`)**：光环士官长式全包覆哑光深枪灰战术头盔（宽幅发光琥珀面甲，不露发不露脸）+ 破旧炭黑兜帽披风 + 猩红残破围巾与灼热余烬 + 血月红黑主色调。
    - **剑士 (`swordsman`)**：超大苍白弯角羊骨头冠（像大帽兜一样压在黑长直与刘海上，阴影/绷带完全遮蔽双眼，露出白皙人类下颌与清冷双唇）+ **深午夜黑 → 靛蓝 → 青白星尘的渐变星光大披风**（非红斗篷！）+ 白皙肌肤配全身凌乱米白亚麻绷带（胸腹、腰胯、前臂手腕与腿部，零铠甲感）+ 凌厉冷银长剑斜斩起手式。
  - **EmberDown 官方 ComfyUI 实体手绘工作流定档（`EmberDown_Anima_正式版`）**：
    - 底模：**`anima-base-v1.0.safetensors`** + `qwen_3_06b_base` + `qwen_image_vae` + 16 通道 `EmptySD3LatentImage`。
    - 独家双画师混血 LoRA 锁死：**`748cm-paint-anima-base-epoch-05 @ 0.90`**（触发词 `748cm_Paint`）+ **`kanzarin_v1_step1500 @ 0.60`**（触发词 `@k4nz4r1n`）；其余辅助 LoRA（`masterpiece` / `Detail Tweaker` / `real_update` / 手部修复）全部 Bypass 避免 AI 塑料反光！
    - 采样与风格词：双段 `er_sde` / `simple`（`CFG 4.0`，二段 `denoise 0.38`），`④B` 关闭自动补商业质量词，正向锁死 **`traditional media, painting (medium), acrylic paint (medium), visible canvas texture, normal quality`** + 极简负向词；稳定输出零 AI 味的实体丙烯画布手绘艺术风格。
- [ ] **「剑士」实机可玩化**：奔跑 / 三段连斩 / 投刃 / 居合斩 / `Shift` 疾影滑步动画与战斗控制器 + 剑士专属篝火改造分支。

### Phase 3 · Act II（炼狱）与 Act III（天堂）+ 终盘打磨
- [ ] **Act II · 炼狱（灰烬人间）**：新视差场景 + 新杂兵/精英 + 新关底 Boss + 炼狱碎片事件。
- [ ] **Act III · 天堂（苍白圣辉）**：纯白圣金反差场景 + 堕落天使系怪物 + 终章 Boss + 真结局拼图。
- [ ] **全盘数值平衡策划 & Windows 正式 Demo 打包导出**（刷新 `EmberDown_Demo_Win64.zip`）。

### 美术资产进度（基于 `EmberDown_Anima_正式版` 实体手绘流）
- [x] **角色全屏伪动态海报**：已完成并实装 **`Assets/Sprites/UI/Posters/poster_ash.png`**（灰烬 · 血月红风暴 `1888×1080`）与 **`Assets/Sprites/UI/Posters/poster_swordsman.png`**（剑士 · 银月蓝紫星海 `1888×1080`）！
- [x] **「剑士」纯色底 32-bit 局内定妆原画与 6 帧待机**：已存档至 `Tools/raw_cache/raw_swordsman.png` 并完成 `swordsman_idle6_sheet.png`（6 帧）与 `icon_char_swordsman.png`（36×36）；后续可基于同一母版继续拆件制作奔跑 / 疾影滑步 / 三段斩击精灵表并打包 Aseprite 工程（等王想好剑士技能与表现后再启动招式帧制作，不提前返工）。

### 像素角色动作规范与流畅度铁律（2026-12-10 复盘笔记 · 供 Phase 2 剑士与后期主角精修对照）
> 参考案例：B 站 `blue蓝云cloud`《创建一个像素角色需要哪些基础动画？》（BV1JZ8Zz9EWn）
- **核心认知**：像素动画“高级、丝滑”的关键**不在于高帧率或堆帧数**（经典 2D 动作游多为 `8～15 FPS`），而在于 **帧间距节奏差（Spacing）、过渡衔接（Transition）与物理重心锚定**。
- **标杆帧数预算参考**：
  - **待机呼吸**：`~11 帧`（胸肩微起伏 + 头发/披风柔顺循环）
  - **移动体系**：行走 `2 帧起步 + 8 帧循环 + 2 帧收步`；奔跑仅 **`2 帧起步 + 6 帧循环 + 7 帧急刹 / 6 帧转身`**（循环帧少反而利落，过渡帧撑起惯性重量感）
  - **多段连击（出招 / 收招分离）**：每段出招仅 **`3～4 帧`**（靠 1～2 帧超大高对比纯白刀光涂抹帧 `Smear` 制造极速爆发感），每段后挂 **`4～5 帧`独立收招回待机**；玩家连点在取消窗口跳过收招直通下一段，停手则自然走完收招回待机，彻底消灭硬切瞬移感
  - **受击 / 死亡 / 技能复用**：受击 `5 帧`；叙事性死亡 `~16 帧`（如撑武器再倒地）；蓄力技与速击拆帧复用（`14 帧` 蓄力突刺减去 `3 帧` 蓄力前摇即得 `11 帧` 速击，长按可循环蓄力帧）
- **四大流畅度铁律**：① **慢处密、快处疏**（拒绝匀速 PPT 摆动）；② **错拍跟随（Overlapping Action）**（急刹时脚先停 → 躯干卸力 → 头发/披风晚 1～2 帧回摆）；③ **脚底与头身比锚点死锁**（零像素抖动/缩水）；④ **状态机先行预留槽位**（`Start / Loop / Skid / Turn` 与 `Windup / Active / ComboCancel / Recovery`），后期美术可采用 **3D 骨骼动作打底 → 降像素渲染 → Aseprite 手修轮廓与夸张刀光** 实现降维提质。

---

## 5. 2026-12-10 会话交接备忘（压缩上下文 / 新对话开局速览！）

### 本轮全部战果（均已 0 警告 0 错误编译并实机验证 `errors: []`）
1. **GitHub 公开仓库 & 首个可玩 Demo Release 上线**：
   - 公开仓库：https://github.com/ignite661/EmberDown （已配规范 `.gitignore` 排除 `.godot/`、`Builds/`、`Tools/raw_cache/`，及含双生海报展示的 [README.md](file:///d:/Godot/GodotProject/EmberDown/README.md)）；
   - 首个 Release：`v0.1.0-demo`（上传 `94.06 MB` 自包含 Win64 压缩包 `EmberDown_Demo_Win64.zip`，注意后续大版本完成后再刷新一次 Release 即可）。
2. **新增两套 ComfyUI 艺术工作流与 LoRA 入库**：
   - 光辉系古典油画纯风景工作流 **`EmberDown_IL_油画风景.json`**（`WAI-Nsfw-Illustrious-17` + `ill\画风\oil.safetensors`（触发词 `0ilstyle` 为数字 0）+ `DramaticLightingSlider` + `Detail_Tweaker` + `dpmpp_2m / karras 38步` + `RealESRGAN_x2plus` 超分锐化至 `~1920×1080`，单张实测 20s；*注意：开着 MuMu 等高显存应用时 8GB 显卡会触发 WDDM 换页变慢，画图时保持 ~6.5GB 空闲显存即飞速*）；
   - 给 **`EmberDown_Anima_正式版.json`** 无损加装局内 `?` 奇遇插图 LoRA 一键开关槽 **`⑬ anima\画师\anima-base-1-flat-color-v3.safetensors`**（默认 BYPASS 不影响海报，画事件图时 `Ctrl+B` 切换）。
3. **主菜单 4A 广角《神曲》油画 + 2.5D 微动态 + 两段式点击归位**：
   - 实装 [poster_title.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/UI/Posters/poster_title.png)（4A 云巅圣堂与十字天光）+ `DepthAnythingV2` 深度图 [poster_title_depth.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/UI/Posters/poster_title_depth.png) + RGB 三通道局部动效遮罩 [poster_title_mask.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/UI/Posters/poster_title_mask.png)；
   - [TitleScreenUi.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/TitleScreenUi.cs) & [MainController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Main/MainController.cs) 完整跑通原生 GPU 2.5D 鼠标深度视差、双相火云/云海流动、十字圣光呼吸、熔岩余烬明灭、全屏铺满、两段式开幕点击归位及选人页返回免重复点击。
   - **已计入后期专项待办（先不管！）**：主菜单标题需专门设计艺术 Logo，全游戏 UI 需后续专门重做去除程序/AI 线条感。
4. **Phase 1 · Milestone 2 核心战斗手感、攻击令牌池与肉鸽独立成长全部落地**：
   - 新增 [AttackTokenPool.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Combat/AttackTokenPool.cs)（默认 `2 近战 / 2 远程` 并发上限 + 错峰间隔 Stagger + 租约 TTL 防死锁 + Boss 冲锋期压制小怪近战槽）；
   - 升级 [EnemyController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Enemy/EnemyController.cs)：无令牌近战/冥犬侧翼包抄游走、提灯灵 Y 轴迂回、焦炭骸骨 `0.21s` 抬手前摇 & 提灯灵 `0.28s` 亮灯前摇（均支持快刀/暴击重击打断释放令牌）、猩红狂化精英变体、血月残怪余烬魂爆 `ForceVanishInEmbers()`、熔炉屠夫 `50%` 血量 **「熔炉过载」二阶段狂暴**；
   - 升级 [DungeonSessionController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Dungeon/DungeonSessionController.cs) & [StageController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Combat/StageController.cs)：接管令牌池、调校 Act I 深度波次/血月 34s 魂爆收尾/狂化精英房/熔炉屠夫 `~437 HP`/黑市定价；
   - 升级 [PlayerController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Player/PlayerController.cs)：新增 `UseRunLocalProgression` 彻底隔绝旧存档局外高强化污染（地牢严格以原生 `100 HP` + 全武器 `Lv.1` 启程，并预留 `UpgradeGunInRun` / `UpgradeMeleeInRun` 给 Milestone 3 篝火锻造直连）。
   - *注：实机体验在纯 Lv.1 下仍偏顺手不算难，Act I 整体难度曲线留待 Milestone 3 遗物与改造系统合拢后统一精调。*

### 下一步核心优先顺序（2026-12-10 调整：玩法核心优先，美术/UI 放后期专攻！）
1. **Act I 肉鸽体验验收与多层拓展评估**：基于已落地的 `FloorBlueprint` 骨架，在试玩 Milestone 3 质变构筑与小数值体系后，决定是否一键开启 `1-1 → 1-2 → 1-3(熔炉屠夫)` 三小层深潜节奏并顺手微调难度手感。
2. **Phase 2 · 第二可玩角色「剑士」可玩化**（按动作规范预留 `起步/急刹/出招收招分离/蓄力拆帧` 状态机 + 剑士专属武器改造分支）+ 刷新 GitHub 仓库与新 Demo Release。
3. **后期美术与 UI 专项抛光**：专属 EmberDown 艺术 Logo、全套去 AI 线条感手工哥特 UI、32-bit 房间装饰（门/宝箱/黑市/石碑）、`flat-color-v3` 奇遇插画与合成器 `title_bgm`。

---

## 6. 2026-12-09 历史归档摘要

### 今日全部战果（均已编译 0 警告 0 错误并实机验证 `errors: []`）
1. **攻克 EmberDown 官方实体手绘工作流（ComfyUI）**：
   - 在 `http://127.0.0.1:8188/` 新建并保存两套独立工作流（未改动原主力档 `anima喵喵正式版`）：
     - **`EmberDown_Anima_正式版`**（16:9 实体丙烯画布海报）：`anima-base-v1.0` + `748cm-paint-anima-base-epoch-05 @ 0.90`（`748cm_Paint`）+ `kanzarin_v1_step1500 @ 0.60`（`@k4nz4r1n`），其余 5 个辅助 LoRA 全 Bypass，`er_sde`，`denoise 0.38`，`traditional media, painting (medium), acrylic paint (medium), normal quality`。
     - **`EmberDown_Anima_立绘底图`**（1024×1024 纯平黄绿幕全身立绘）：`miaomiaoHarem_anima14` + `kanzarin_v1_step1500 @ 0.55` + `euler`，专供局内 32-bit 像素抠图转制。
2. **双角色终极海报 & 原生 UV 伪动态选人界面**：
   - 实装 [poster_ash.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/UI/Posters/poster_ash.png)（士官长头盔灰烬 · 血月红风暴）与 [poster_swordsman.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/UI/Posters/poster_swordsman.png)（羊骨帽兜 + 蓝青渐变星光披风 + 全身绷带剑士 · 银月星海）。
   - [CharacterSelectUi.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/CharacterSelectUi.cs) 彻底根治像素吸附引起的背景抖动：改用原生分辨率 UV 着色器实现局部胸肩规律呼吸 + 披风微风拂动 + 自发光脉动，并升级双层加色发光余烬/星尘粒子。
3. **剑士 32-bit 像素精灵与头像正式换血**：
   - 归档 [raw_swordsman.png](file:///d:/Godot/GodotProject/EmberDown/Tools/raw_cache/raw_swordsman.png)，经 [build_swordsman_from_art.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_swordsman_from_art.py) 产出无撕裂 6 帧待机 [swordsman_idle6_sheet.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/Player/Showcase/swordsman_idle6_sheet.png) 与 36×36 星银斜面框头像 [icon_char_swordsman.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/UI/icon_char_swordsman.png)。
4. **全局字体升级（方案 ④）与主菜单/BGM 骨架**：
   - 装入免费商用 **霞鹜文楷 Medium (`LXGWWenKai-Medium.ttf`)** + **Cinzel Bold (`Cinzel-Bold.ttf`)** + 像素符号 Fallback；
   - 搭好 [TitleScreenUi.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/TitleScreenUi.cs) 与 [AudioManager.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Autoloads/AudioManager.cs) 的 `PlayBgm("title_bgm")` 自动淡入循环接口（明日画专属主菜单图 + 重打磨极简排版 + 接王的合成器 BGM）。
5. **肉鸽核心模式终极定案 & Milestone 1 可玩落地**：
   - 写入完整蓝图 [DESIGN_ACT1_DUNGEON.md](file:///d:/Godot/GodotProject/EmberDown/DESIGN_ACT1_DUNGEON.md)，并完成 **Milestone 1**（`Scripts/Dungeon/*` + `DungeonMinimapHud.cs` + `CemeteryEnvironment.BuildCourtyard`），已从选人页「启程 ›」直接进入 10 间连通以撒血月地牢游玩！
