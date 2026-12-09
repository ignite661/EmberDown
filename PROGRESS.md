# EmberDown 开发进度、架构约定与未来规划总档案

> 最后更新：2026-12-09 · 引擎：Godot 4.5.1 (.NET / C#, `net8.0`) · 分辨率：`640×360` 逻辑画布（`canvas_items` 缩放 + `Nearest` 硬像素与 2D 像素吸附，默认窗口 `1280×720`，`F11` 全屏）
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
  - **碎片化叙事**：**禁止在主界面或选人页大段铺陈世界观口号**，把世界观与故事线自然藏进局内**奇遇事件、遗物短语、怪物与场景细节**中，让玩家在游玩中自己拼出真相。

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

### 待优化 / 明日视觉与音频待办
- [ ] **主菜单 (`TitleScreenUi.cs`) 视觉重做 + 合成器 BGM 实装**：
  - 用 `EmberDown_Anima_正式版` 绘制专属 16:9 实体丙烯手绘主菜单背景图（`Assets/Sprites/UI/Posters/poster_title.png`）替代现有墓道兜底背景；
  - 重新打磨主菜单极简排版（不堆砌静态死板文字标题，若保留标题必须配专属呼吸/余烬浮现入场动画）；
  - 接入王亲手用合成器制作的主菜单 BGM（`Assets/Audio/Music/title_bgm.ogg/.wav/.mp3`）。

### Phase 1 · Act I 地狱肉鸽完整闭环（下一阶段核心主线！详见 `DESIGN_ACT1_DUNGEON.md`）
- [x] **Milestone 1 · 以撒式实体门网格地牢 + 初代并行刷怪导演 (`DungeonFloorGenerator` + `DungeonSessionController` + `RoomDoor` + `SpawnTelegraph` + `DungeonMinimapHud`)**：
  - Act I `5×5` 网格生成 10 间连通房（起始/普通清剿/血月 32s 潮汐/精英/金宝箱/篝火/黑市商店/暗黑奇遇/熔炉屠夫 Boss），纵向可行走战场从 `172px` 拓宽至 **`212px`**（`WalkY: 126..338`），彻底移除局内封路铁栏杆改用自然古墓石墙与四向发光哥特门；
  - 已清房移速 `+35%` + 右上角极简小地图（`Tab` 展开 + 点击已清房 1 秒余烬瞬移）+ 地面 `0.85s` 暗红裂土法阵预警（踩中自动挪位）+ 清房全图金币磁吸 + 篝火/宝箱/黑市/奇遇 `E` 键实景交互均已跑通！
- [ ] **Milestone 2 · 攻击令牌、地牢 32-bit 美术精修与数值平衡**：
  - 实装全局 `AttackTokenPool`（同屏最多 2 近战/扑击 + 2 远程开火，保护 `1.15s` 严格翻滚手感）；
  - 将四向 `RoomDoor`、金色宝箱、黑市地摊、血月石碑等临时 `ColorRect` 占位升级为统一 32-bit 哥特像素贴图与灯光演出；
  - 精细调校 Act I 各类房间的刷怪波次密度、血量成长曲线与经济产出数值。
- [ ] **Milestone 3 · 重局内机制质变构筑 (`RunState` + `RelicRuntime` + 场景化功能房)**：
  - 实装首批 12 件改变玩法规则的质变遗物 + 场景化金色宝箱房 / 篝火锻造房（回血 40% OR 武器 Lv.3/Lv.5 质变 2 选 1）/ 黑市地摊商店 / 碎片化暗黑奇遇祭坛 (`?`)，串联关底 **熔炉屠夫 Boss** 形成完整可重玩肉鸽大闭环！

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

---

## 5. 2026-12-09 会话交接备忘（新对话开局速览！）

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

### 下个对话优先顺序
1. **主菜单视觉与音频升级**：用 `EmberDown_Anima_正式版` 绘制 `poster_title.png`，重做 `TitleScreenUi.cs` 极简排版（去静态死板标题或加呼吸动效），接入王的合成器 `title_bgm`。
2. **Phase 1 · Milestone 2 & 3 逐步打磨**：补 `AttackTokenPool` 攻击令牌、将门/宝箱/商店/石碑升级为精致 32-bit 像素美术、调优刷怪与经济数值，并落地首批 **12 件重局内机制质变遗物** 与 **篝火 Lv.3/Lv.5 武器改造二选一**！
