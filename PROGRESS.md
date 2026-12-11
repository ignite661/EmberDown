# EmberDown 开发进度、架构约定与未来规划总档案

> 最后更新：2026-12-12（`v0.1.2-dev`）· 引擎：Godot 4.5.1 (.NET / C#, `net8.0`) · 分辨率：`640×360` 逻辑画布（`canvas_items` 缩放 + `Nearest` 硬像素滤镜 + `physics_interpolation=true` 原生高刷平滑移动，默认窗口 `1280×720`，`F11` 全屏）
> 项目路径：`d:\Godot\GodotProject\EmberDown` · GitHub：https://github.com/ignite661/EmberDown · 姐妹协作：星喵（架构/主程/管线）+ 夕娜（音频/协同实现）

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
| **32-bit 自机动作状态机与动捕驱动 2D 管线（Ash v3.1 定版）** | 100% | `Scripts/Player/PlayerController.cs` + `Assets/Sprites/Player/Rig/` + `Tools/build_hero_v3.py` + `Tools/pixel3d_pipeline/extract_fbx_pose2d.py`：保留原画级 32-bit 颜值，实装完整动作状态机（`Idle8` 8 帧战术呼吸、`RunStart2` 2 帧爆发起步、`Run8` Mixamo 真人动捕 2D 骨骼驱动 25°–28.5° 大跨步疾驰、`RunStop5` 5 帧 340ms 丝滑急停刹车+红围巾翻越回折、`Hurt2` 2 帧后仰、`Roll6` 6 帧严格无敌翻滚）；双持枪姿态自动切换（纯奔跑士兵 76 式低姿斜抱 `arm_m4a1_sprint` / `arm_pistol_sprint` 且肩甲大臂死锁肩窝 ↔ 开火 0 延迟瞬切平端稳射）；全身 6 帧二段连斩（`hero_slash_combo1_6f` 正手斜下重斩 ↔ `hero_slash_combo2_6f` 反手上撩连斩，手绘像素 Smear + F3–F5 独立可取消收刀 + 命中 F1 Smear 定格卡肉）；克制渐隐 4×3 细石脚尘 + 120ms 动作输入缓冲 + 脚下弹药/换弹/翻滚微条 + 头顶切枪名 |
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
4. **2D 动捕骨骼驱动 + 双层挂点防组合爆炸（2026-12-12 正式定型，Phase 2「剑士」直接复用！）**：
   - 新增远程武器挂点仅需 3 张图：① 平射臂 `arm_<id>.png`；② 低姿冲刺抱枪臂 `arm_<id>_sprint.png`（均 `96×96`，肩膀枢轴锁死中心 `(48, 48)`）；③ `72×36` 军械侧视图 `icon_<id>.png`。
   - **大臂/肩甲防分离铁律**：分层手臂挂点必须 100% 死锁躯干真实肩窝 `sh_pos`，禁止让包含金属肩甲的手臂做大位移或 `> ±2°` 的大幅甩动（否则实机会出现“手臂和身体分离”的诡异感）。
   - **近战/特技采用全身一体化精灵表**（如 `hero_slash_combo1_6f.png` / `hero_slash_combo2_6f.png`），进入全身动作时隐藏武器手臂层，配合 `Active / Cancellable Recovery` 黄金节奏与手绘硬边像素 Smear 涂抹帧。
   - **Pillow 多帧 GIF 预览铁律**：多帧动态 GIF 必须拼接全帧构建一张全局 128 色 `MEDIANCUT` 主调色板并关闭抖动（`dither=NONE, optimize=False`），杜绝逐帧 `ADAPTIVE` 调色板错位花屏！
5. **编译与工具路径**：
   - Godot 4.5.1 Mono：`D:\Godot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe`（已装 `4.5.1.stable.mono` 官方导出模板）
   - Python（含 PIL / NumPy / SciPy）：`E:\ComfyUI_windows_portable\python_embeded\python.exe`
   - FFmpeg：`C:\Users\ffmpeg-8.1.1-essentials_build\bin\ffmpeg.exe`
   - Aseprite CLI：`D:\Pixel\Aseprite\Aseprite\aseprite.exe`
   - Blender 5.2.4 LTS：`D:\soft\blender-5.2.4-windows-x64\blender.exe`（无头 `BLENDER_EEVEE` + `taa_render_samples=1` + `filter_size=0.01`，供 Mixamo `.fbx` 6 秒烘焙 2D 转描垫帧参考！）
   - 原始免费开源素材库备份：`d:\Godot\GodotProject\Assets\GothicVaniaCemetery\`、`d:\Godot\GodotProject\Assets\AudioPacks\`、`d:\Godot\GodotProject\Assets\pixelfx-godot\`。
   - 编译前若游戏正在运行请先调 `godot-toolkit_godot:stop_project`；新增图片/音频/`.res` 后必须跑一次无头 `--import`。

---

## 4. 未来分期规划与待办清单（垂直切片推进）

### 待优化 / 后期美术、UI 与音频专项待办（★ 策略定调：核心玩法优先，美术与 UI 留待玩法成型后集中专攻！）
- [x] **主菜单 (`TitleScreenUi.cs`) 广角《神曲》油画底图 + 2.5D 微动态 + 两段式点击归位**：
  - 已新建光辉系专属古典油画风景工作流 `EmberDown_IL_油画风景.json`（`WAI-Nsfw-Illustrious-17` + `ill\画风\oil.safetensors` + `DramaticLightingSlider` + `dpmpp_2m/karras` + `RealESRGAN_x2plus` 超分），并给 `EmberDown_Anima_正式版.json` 加装局内 `?` 奇遇插图 LoRA 槽 `anima-base-1-flat-color-v3.safetensors`（默认 BYPASS）；
  - 已定稿并全屏实装 4A 广角云海圣堂油画 `poster_title.png` + `DepthAnythingV2` 深度图 `poster_title_depth.png` + RGB 动效遮罩 `poster_title_mask.png`，跑通原生 GPU 2.5D 鼠标景深视差、双相火云/云海流动、十字圣光呼吸、熔岩明灭及两段式点击归位状态机。
- [ ] **【高优美术专项】Act I 地图地板彻底重置（替换劣质紫砖）**：
  - 现状痛点：`Assets/Sprites/Environment/Cemetery/road_25d_tile.png` 系早期代码生成的纯紫矩形+噪点砖，且原高仅 `188px` 在 `228px` 宽庭院中竖向平铺导致底部 `40px` 透视穿帮；
  - 重置方向：改用真正的 32-bit 手绘暗黑墓园石板地表组合块 + 裂纹/青苔/残碑/血阵随机变体 + 墙根柔和暗角过渡。
- [ ] **【后期氛围专项】枪口动态瞬光 + 持久战场留痕 + Foley 拟音**：
  - 开枪 `0.05s` `PointLight2D` 暖光照明、当前房内持久留存弹壳/血迹/爆痕、踏步碎石与弹壳叮当拟音 + 轻度古墓石室混响。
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
  - **四大功能房实装（占位块高效呈现，留待后期美术专项替换）**：金色圣坛 & 精英房通关必掉 **3 选 1 遗物**；余烬篝火支持 **休整回 3 HP + 满弹** 或 **余烬铸魂（强化 +1 级并直接解锁二选一武器质变）**；黑市地摊固定缓存 **2 件遗物 + 血瓶 + 弹药箱**；`?` 祭坛轮换 **5 个《神曲》碎片奇遇事件**；`CombatHud` 左上角新增紧凑遗物/改造微标栏（悬停看详情）。
- [x] **Milestone 3.5 · Act I 五小层深潜闭环（`1-1` → `1-5 熔炉屠夫`）与动作手感/数值精修（2026-12-11）**：
  - **五小层递进蓝图 (`FloorBlueprint` + `DungeonFloorGenerator` + `DungeonSessionController`)**：`1-1 血月墓缘 (6房, 0.85×)` → `1-2 焦炭浅墓 (7房, 1.0×, 首座篝火+潮汐)` → `1-3 猩红回廊 (7房, 1.15×, 精英+黑市+宝箱)` → `1-4 死寂冥穴 (8房, 1.32×, 次座篝火+黑市+潮汐+精英)` → `1-5 熔炉深渊 (7房, 1.50× + 150 HP 关底熔炉屠夫)`；`1-1`~`1-4` 最远房间为 **`RoomType.Descent` 深渊守关房**，清完守关精英升起深渊传送门（可先回头搜刮再按 `E` 下潜，角色血量/弹药/金币/遗物/武器改造跨层 100% 继承）。
  - **五大核心手感与可读性打磨**：`StageCamera` 改为随面朝平滑前瞻 `±34px`；`PlayerController` 新增 **120ms 翻滚/快刀/点射输入缓冲**、高响应起停加速、翻滚取消挥刀后摇与挥刀后半段提前接开枪、普通快刀 `22ms`/爆头 `18ms`/主角受击 `42ms` 微顿帧；`CombatHud` 实装**受伤红边瞬闪**、**熔炉屠夫专属底部血条（含二阶段过载变色）**与跨层房点刷新；`EnemyController` 新增全兵种头顶锐利 `!` 前摇预警、熔炉屠夫二阶段冲锋收尾双火球散射，以及匹配五小层节奏的 62% 小怪金币掉率曲线。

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

## 5. 2026-12-11 ~ 12-12 详尽交接总账（新窗口开局必读 · 已推送 `v0.1.2-dev`）

> **新窗口快速接续提示**：本轮所有代码、精灵表、`.import` 及 `.aseprite` 工程均已 **0 警告 0 错误编译**、实机反复打磨验收并提交至 GitHub `origin/main`（标签 **`v0.1.2-dev`**）。新窗口直接按下方「5.4 明日精确优先顺序」推进即可，无需返工今日已定版内容！

### 5.1 本轮四大核心战果（全部实机验证通过）

#### ① Act I 五小层纵深地牢闭环（`1-1` → `1-5 熔炉屠夫`）
- 修改文件：[DungeonTypes.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Dungeon/DungeonTypes.cs)、[DungeonFloorGenerator.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Dungeon/DungeonFloorGenerator.cs)、[DungeonSessionController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Dungeon/DungeonSessionController.cs)、[DungeonMinimapHud.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/DungeonMinimapHud.cs)、[DungeonChoiceModal.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/DungeonChoiceModal.cs)。
- **5 层递进蓝图 (`FloorBlueprint.CreateAct1Floor(1..5)`)**：
  - `1-1 血月墓缘`（6 房，难度 `0.85×`）→ `1-2 焦炭浅墓`（7 房，`1.0×`，首座篝火+血月潮汐）→ `1-3 猩红回廊`（7 房，`1.15×`，精英+黑市+宝箱）→ `1-4 死寂冥穴`（8 房，`1.32×`，次座篝火+黑市+潮汐+精英）→ `1-5 熔炉深渊`（7 房，`1.50×` + `150 HP` 关底熔炉屠夫）。
- **新增 `RoomType.Descent` 深渊守关房**：`1-1`～`1-4` 最远房间清剿守关精英后升起互动深渊传送门，允许玩家先 `Tab` 回头搜刮全层再主动按 `[E]` 下潜；跨层 100% 继承血量、弹药、金币、总击杀、遗物与武器改造。

#### ② 引擎级高刷丝滑底座、输入缓冲与怪物脱僵演出
- 修改文件：[project.godot](file:///d:/Godot/GodotProject/EmberDown/project.godot)、[StageCamera.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Combat/StageCamera.cs)、[Projectile.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Combat/Projectile.cs)、[EnemyController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Enemy/EnemyController.cs)、[CombatHud.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/CombatHud.cs)、[GameCatalog.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Data/GameCatalog.cs)。
- **根治高刷屏微卡顿/楼梯跳动**：开启 `physics/common/physics_interpolation=true`，关闭 `snap_2d_transforms_to_pixel` / `snap_2d_vertices_to_pixel`（保持 `default_texture_filter=0 Nearest` 像素锐利）；`StageCamera` 迁入 `_PhysicsProcess` 锁步插值并加入面朝平滑前瞻 `±34px` 与切房 `ResetPhysicsInterpolation()`。
- **战斗手感与可读性**：`PlayerController` 新增 **120ms 翻滚/快刀/点射输入缓冲**、倒退风筝反帧步频、普通快刀 `22ms`/爆头 `18ms`/主角受击 `42ms` 微顿帧；`CombatHud` 实装**主角受击红边瞬闪**与**熔炉屠夫专属底部 Boss 血条**；`EnemyController` 新增全兵种破土而出弹起+碎土、10px 防鬼畜转身死区、步态摇摆、头顶锐利 `!` 前摇、真拉弓蓄力→前扑+暗红爪光、熔炉屠夫 P2 冲锋双火球散射与 62% 小怪金币掉率曲线。

#### ③ 里程碑突破：「Mixamo 2D 骨骼提取 + 原画级 2D 分件」像素动画管线
- 新建核心生产管线：
  - [extract_fbx_pose2d.py](file:///d:/Godot/GodotProject/EmberDown/Tools/pixel3d_pipeline/extract_fbx_pose2d.py)：由本地 **Blender 5.2.4 LTS** 无头运行，直接从任意 Mixamo `.fbx` 提取真实人类 3D 骨架并自动 `Hips` 水平去位移归中，投影输出 `96×96` 画布精确 2D 关节坐标与腿/躯干角度曲线 JSON（已产出 `Tools/raw_cache/mixamo_rifle_run_pose2d.json`）。
  - [build_hero_v3.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_hero_v3.py)：100% 沿用高清定妆原画 `Tools/raw_cache/raw_hero_idle_qwen.png` 的暗黑兜帽/琥珀目镜/金属肩甲/战术胸甲/金属护膝/系带军靴，融合 Mixamo 真实动捕骨骼曲线、行波/贝塞尔双尾余烬红围巾、燕尾长风衣与手绘硬边像素 Smear 涂抹弧光，一键批量产出全部游戏精灵表、可二次手修 `.aseprite` 工程、3× 接触检视表及共享调色板零花色 4× GIF！
  - 辅助转描工具（备用）：[bake_fbx_to_pixel.py](file:///d:/Godot/GodotProject/EmberDown/Tools/pixel3d_pipeline/bake_fbx_to_pixel.py)、[blender_pixel_common.py](file:///d:/Godot/GodotProject/EmberDown/Tools/pixel3d_pipeline/blender_pixel_common.py)、[pixel_post.py](file:///d:/Godot/GodotProject/EmberDown/Tools/pixel3d_pipeline/pixel_post.py)（可将任意 Mixamo `.fbx` 6 秒烘出垫帧参考）。
- 王本地已下载的 Mixamo `.fbx` 动作源路径：`C:\Users\Administrator\Downloads\{Rifle Run,Run Left,Run Right,Strafing}.fbx`。

#### ④ 主角「灰烬 (Ash)」v3.1 全套动作大修与状态机重构（★ 已获王实机终审定版！）
彻底根治了旧版「跑步像小碎步」和「出刀像小鸭子划水」两大顽疾，[PlayerController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Player/PlayerController.cs) 升级为专业动作状态机（`Idle / RunStart / RunLoop / RunStop / Hurt` + `Dodge` + 全身 `Slash` 二段连斩），全部新增/更新定版资产如下：

| 资产路径（均在 `Assets/Sprites/Player/Rig/`，单帧 `96×96`，脚底基线 `y=90`） | 帧数与节奏 | 核心工艺与实机定版表现 |
| :--- | :--- | :--- |
| `hero_body_idle8.png`（兼留 `hero_body_idle6.png`） | 8 帧 · `115ms/f` | 保留原画满配大腿枪套与褶皱，加入微俯战术戒备、平滑呼吸、护目镜琥珀流光与绵密双飘带行波 |
| `hero_body_run_start2.png` | 2 帧 · `48ms/f` | 屈膝低姿蓄力 → 后脚爆蹬迈出第一大步，丝滑切入 `RunLoop` |
| `hero_body_run8.png` | 8 帧 · `66ms/f` | Mixamo `Rifle Run.fbx` 真人动捕驱动：`25°–28.5°` 低重心战术前倾 + `38px+` 霸气跨步 + 后脚蹬直 + `105°` 利落折叠 + 陀螺仪稳头 |
| `hero_body_run_stop5.png`（**王满分认证定版！**） | 5 帧 · `85/78/65/58/54ms`（`340ms`） | 前靴狠蹬刹地 + 身体后仰 + **红围巾翻越兜帽 → 前甩峰值驻留 → 顶沿回折 → 后垂 → 归位**（零瞬移，随时可被操作 0 延迟打断） |
| `arm_m4a1_sprint.png` & `arm_pistol_sprint.png` | 单帧挂点 | **士兵 76 式低姿斜抱冲刺**（`12.5°/13.5°` 压枪重心，肩甲与大臂 100% 焊死躯干肩窝防分离、仅 `±1.4°` 稳重随步微韵）；纯奔跑自动启用，开火及 `0.38s` 瞄准滞留/倒退风筝 0 延迟瞬切水平端枪 `arm_m4a1` / `arm_pistol` |
| `hero_slash_combo1_6f.png` & `hero_slash_combo2_6f.png`（**王满分认证定版！**） | 各 6 帧 · `42/52/52/54/58/62ms` | **全身一体化二段连斩**（正手斜下重斩 ↔ 反手上撩连斩，0.65s 内连按 `K` 自动交替）：跨步弓箭步 + 扭腰拧肩 + **手绘硬边纯白/炽金像素 Smear 巨幅弧光** + `F3–F5` 独立收刀（可随时开枪/连斩/翻滚无缝取消）；命中敌人时缩短前摇至 `22ms` 闪电拔刀并在 **F1 巨幅 Smear 帧精准同步定格卡肉**！ |
| `hero_body_hurt2.png` | 2 帧 · `75/80ms` | 受击后仰硬直 + 围巾震飞，操作移动/翻滚/挥刀可立即挣脱 |
| **渐隐像素微尘系统 (`SpawnDustBurst`)** | 世界坐标 Sprite2D | 精致 `4×3` 古墓灰紫细石尘粒；仅在奔跑蹬离 `F0/F4` 轻扬 `1–2` 粒（起步 `2` 粒、急停 `3` 粒），`alpha 0.45→0.0` 平滑 `Quad` 渐变消散（已修正初版过大过密问题，克制高级） |
| 可二次精修 `.aseprite` 工程（`Assets/Sprites/Player/Showcase/`） | 5 套 | `ash_v3_run8_mocap_sprint.aseprite`、`ash_v3_run_stop5.aseprite`、`ash_v3_slash_combo1.aseprite`、`ash_v3_slash_combo2.aseprite` 等 |

### 5.2 已确认避坑的废弃路线（新窗口切勿重走！）
1. **放弃 3D 建模直出角色**：
   - 混元 3D 内置「概念设计」生成的是美漫写实 8 头身特种兵，与本作 32-bit 2D 像素画风严重割裂（且未耗费建模次数）；
   - 纯 Python/Blender 代码给 `Y-Bot` 拼装方块盔甲（实验存档脚本 `Tools/pixel3d_pipeline/{build_ash_3d_proto,dress_and_bake,run_ash_proto}.py`）体型单薄、头盔显鼓包，无法匹敌我们原生 2D 原画质感；
   - **已锁定最终路线**：永远保留 **2D 像素原画分件 + Mixamo 2D 骨骼曲线驱动 + 全身关键帧/Smear + Aseprite 精修**，继续锁定 **2.5D 左右 2 朝向操作**不变。
2. **手感/特效调校经验教训（已解决，切勿倒退）**：
   - 奔跑手臂严禁脱离肩窝大幅晃动（大臂必须稳死锁肩窝，摆幅 `<= ±1.5°`）；
   - 脚底尘土务必克制（每半步 `1–2` 粒小细尘渐隐即可，切忌高频大白烟团）。

### 5.3 已知小瑕疵备忘（极易顺手修）
1. **数值平衡待修**：`M4ExplosiveMag`（[RelicRuntime.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Combat/RelicRuntime.cs) 每 6 发 M4A1 触发 `56px` / `4` 伤害 AOE）在当前 `6~10 HP` 小数值体系下严重超模（王评价“必须砍进下水道”），需与王敲定削弱数值（建议每 8 发、`2` 点 AOE 伤害、`44px` 半径）并同步更新 [RelicData.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Data/RelicData.cs) 描述文本。
2. **唯一启动黄字提示**：`StageCamera.cs` 当前把 `ProcessCallback = Camera2DProcessCallback.Physics;` 写在 `_Ready()` 里，比 `AddChild()` 晚一拍，日志仍会打一条无害警告 `Camera2D overridden to physics process mode`；移入无参构造函数 `public StageCamera()` 即可实现真正 100% 纯白净日志。

### 5.4 明日新窗口推荐优先顺序（可直接开干！）
1. **P0（10 分钟快手开胃）**：削弱 `M4ExplosiveMag` + 顺手修掉 `StageCamera` 构造函数警告。
2. **P1（核心视觉大头 · 王明确点名提上日程！）**：**Act I 古墓庭院地板彻底重置**
   - 彻底替换劣质程序紫砖 [road_25d_tile.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/Environment/Cemetery/road_25d_tile.png)（原高 `188px` 竖向平铺进 `228px` 庭院导致底部 `40px` 透视穿帮）并升级 [CemeteryEnvironment.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Combat/CemeteryEnvironment.cs) 地板渲染：改用真正的 32-bit 暗黑哥特石板庭院地表（石板错缝、裂缝、青苔、随机种子装饰碎石/地砖变体、四壁边缘柔和暗角过渡，零透视折返接缝！）。
3. **P2（角色内容大迈进 · 直接复用今日定版动作管线！）**：**Phase 2 第二可玩角色「剑士 (Swordsman)」实装**
   - 直接复用 `extract_fbx_pose2d.py` + `build_hero_v3.py` 管线与 `PlayerController` 的 `Start/Loop/Skid` + `Active/Recovery` 状态机，基于已定妆母版 `Tools/raw_cache/raw_swordsman.png` 制作剑士奔跑、三段长剑连斩（自带星银 Smear）、投刃、居合斩、疾影滑步与专属篝火改造。
4. **P3（中后期抛光池 · 王已明确延后，勿抢跑）**：
   - 氛围与听觉 pass（枪口 `PointLight2D` 瞬光、房内持久弹壳/血迹、脚步/弹壳拟音与石室混响）；
   - 《神曲》神谕奇遇卡片（`flat-color-v3` 扁平宗教插画 + 短诗）；
   - 专属艺术标题 Logo、全套去 AI 线条手工哥特 UI 重制、接入王的合成器 `title_bgm`。

---

## 6. 2026-12-10 历史归档摘要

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

## 7. 2026-12-09 历史归档摘要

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
