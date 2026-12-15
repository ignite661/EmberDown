# EmberDown 开发进度、架构约定与未来规划总档案

> 最后更新：2026-12-16 00:20（已打包推送小版本 **`v0.1.6`** 至 GitHub `main` + Tag `v0.1.6` · 全量 `--import` 并 `0 警告 0 错误` 编译通过，`NotoSerifSC-UI.ttf` 已刷新至 1,623 字 / 678.0 KB，实机 Vulkan `--boss` / `--dungeon` 均 `0 ERROR / 0 WARNING / 0 LEAK`）· 引擎：Godot 4.5.1 (.NET / C#, `net8.0`) · 分辨率：`640×360` 逻辑画布（`canvas_items` 缩放 + `Nearest` 硬像素滤镜 + `physics_interpolation=true` 原生高刷平滑移动，默认窗口 `1280×720`，`F11` 全屏）
> 项目路径：`d:\Godot\GodotProject\EmberDown` · GitHub：https://github.com/ignite661/EmberDown · 姐妹协作：星喵（架构/主程/美术工坊）+ 夕娜（`http://127.0.0.1:3080/` `GodotProject` 并行执行子代理 / 音频）

---

## 1. 游戏定位、审美红线与核心设计蓝图

### 1.1 核心定位
- 原创暗黑哥特 32-bit 像素风 **2.5D 硬核动作肉鸽**（纯原创 IP）：
  - **局内推图模式（2026-12-13 重大架构进化定案！）**：**《杀戮尖塔》式横向水平分叉命运星图（路线博弈抉择） × 清房展卷选路 → 实体哥特大门破土升起 × 《土豆兄弟》并行刷怪轨道引擎 × 重局内机制质变 Build**：
    - **核心空间哲学（王的灵魂小巧思！）**：星图采用 **从左至右的水平展开（绝非自下而上的等级天梯）**——地狱、人间（炼狱）、天堂不是上下级，而是平等的水平地平线：**众生皆平等，神不比谁高贵，人也不全是平庸的，恶魔和野狗也会有高洁的灵魂！**
    - **单幕四拍呼吸结构（预留三幕 + 集齐三圣印进隐藏第四幕真结局）**：前段发育起手 → **全路线必经「中期喘息大宝箱」** → 后段高随机多门博弈（含稀世高回报 **「神谕圣堂」** 与刺激的偶发双精英门） → 战前最终篝火 → 关底固定 Boss（Act I 熔炉屠夫）。
    - **地图呈现定调（90 分王认证路线 B！）**：泛黄焦边羊皮古卷（纸纤维内以暖褐铜版蚀刻水印柔和融入 1841 卢浮宫公版《万魔殿》与多雷灵魂风暴）× 自研沾水羽笔纯黑粗犷涂鸦星徽 × 鲜红朱砂毛笔落印 × 随章节变化的暗黑小调星辰钟磬与深渊暗涌声景。
    - 单房继续沿用多条并行刷怪轨道 + `0.85s` 地面裂土法阵预警（踩中自动挪位）+ 全局 `2 近战 / 2 远程` 攻击令牌池，清房全图金币磁吸。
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
| **全前端零 AI 味哥特 UI 体系（冷开场 + 主菜单 + 选人 + 暂停 + HUD + 弹窗 + 小地图）** | 100% | `Scripts/UI/{TitleScreenUi,CharacterSelectUi,GothicUiTheme,CombatHud,PauseOverlay,DungeonChoiceModal,DungeonMinimapHud}.cs` + `Tools/{build_title_ui_assets,build_gothic_ui_assets}.py` + `Assets/Sprites/UI/{Title,Gothic}/` + `Assets/Fonts/NotoSerifSC-UI.ttf`（全项目脚本自动采集 1,441 字、605.5 KB 零字体回退）：1.85s 纯黑十字余烬圣徽冷开场 → 方案 B 左翼画卷主菜单（纯英文 3D 金属雕刻 Logo + 思源雕版宋体柔影排版 + 定制羽化暗金光带/菱锋星芒游标 + 墨染设置抽屉与锻铁菱形音量滑块）→ 左翼无缝羽化墨纱无框选人档案与锻铁鎏金槽位 → 同源墨染暂停界面（彻底淘汰原生 `HSlider`）→ 全站零圆角锻铁曜石 HUD/小地图/遗物篝火奇遇弹窗 + 柔化径向受击血晕 + 魂系浮空 Boss 血条 |
| **72×36 军械图鉴与角色徽章图标** | 100% | `Assets/Sprites/UI/{icon_knife,icon_pistol,icon_m4a1,icon_hero_avatar,icon_char_swordsman,icon_char_locked,icon_char_swordsman_w1~3}.png`（工具 `Tools/build_weapon_art.py` & `Tools/build_char_select_icons.py`） |
| **Act I 血月墓道 & 2.5D 玄武庭院环境** | 100% | `Scripts/Combat/CemeteryEnvironment.cs` + `Tools/build_cemetery_road.py` + `Assets/Sprites/Environment/Cemetery/`：Godot 4.5 `Parallax2D` 3 层视差、**Style B1 精雕玄武大石板**（`512×232` 零竖向穿帮 + `road_25d_normal.png` 像素法线联动 4 盏摇曳 `PointLight2D` 火盆实时凹凸打光 + 房间种子随机贴花 `floor_decal_0..3.png`）、重绘哥特矮石墙/铁围栏/32-bit 砌石左右侧壁 `side_wall_tile.png` /双层玄武石火盆基座 `brazier_stand.png`（承接 `brazier_flame.res` 原生三脚铁火盆）、纵向 `212px` 宽庭院 + `54px` 加高北拱门 |
| **横向尖塔命运星图、破土大门与神谕圣堂（`v0.1.5` · 破土大门圆满收官！）** | 95% | `Scripts/Dungeon/{DungeonTypes,ActMapGraph,ActMapGenerator,DungeonSessionController,RoomDoor,SpawnTelegraph}.cs` + `Scripts/UI/{ActStarMapUi,DungeonChoiceModal,CombatHud}.cs` + `Tools/{build_starmap_parchment_v3,build_starmap_audio,build_gothic_gates}.py` + `Assets/Sprites/UI/StarMap/*` + `Assets/Sprites/Environment/Gates/*`：11 列横向非交叉分叉羊皮古卷星图（二阶弹簧微交互 + 立体朱砂火漆印章 + 纸面右键手绘路线 + 上下游聚焦隔离 + 6.5 FPS 沸腾引导圈）；**9 座房型专属色彩 32-bit 法线哥特破土大门（四拍震屏破土 + 实时 `PointLight2D` 泼光 + 原生 1× 实体彩绘 3 帧门扉幻象）已正式定版！** |
| **32-bit 敌人美术、完整 6 态状态机与 Act I 完整阵容 + 关底双形态 Boss「守棺苦行王」** | 100% | `Scripts/Enemy/{EnemyController,BossChestBeam,BossCoffinTurret}.cs` + `Scripts/Data/{EnemyData,GameCatalog}.cs` + `Tools/{enemy_art_lib,build_enemies_creativekind,build_enemy_blood_skeleton,build_enemy_bell_penitent,build_enemy_cinder_cage,build_enemy_flayer_seraph,build_boss_coffin_king_sheets,build_monster_bestiary_gifs}.py` + `Assets/Sprites/Enemies/`: 根治太空步/倒走，Act I 6 种小怪全部 5 态满配实装；**关底首领全量重塑为「守棺苦行王」（Nano Banana 3 × 32-bit 锚点锁定母版 + 16 张 0 裁边精灵表 + 6 技能双形态 + 50% 锁血爆甲 + 独立悬浮十字青铜棺炮台 + X 轴 `0.22s` 灼烧帧伤胸炮 + JOJO 西撒同款天降挤爆血肉永眠墓碑 + `-- --boss` 一键直达试玩！）** |
| **20 通道真枪音频、暴击与场景化星辰声景** | 95% | `Scripts/Utils/SfxFactory.cs` + `Scripts/Autoloads/AudioManager.cs` + `Assets/Audio/Sfx/`（42 条 16-bit 44.1kHz PCM WAV）：夕娜精制 USP-S/M4A1/M9/爆头 Dink/暴击/换弹/翻滚 + **新增 Act I 命运星图 10 条场景化音色**（暗黑弗里吉亚小调星辰钟磬 3 变体按列移调、精英血弦震颤、神谕圣堂古钟、展卷/收卷/落印、无缝循环深渊风鸣哀嚎声景、大门破土轰鸣，**获王高度好评！**） |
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
5. **自机与全兵种比例定标铁律（2026-12-12 实机终审永久锁定！）**：
   - 在逻辑画布 `640×360`（庭院可走纵深 `212px`）下，所有 `96×96` 标准自机模板（脚底基线 `y=90`）统一锁定 **`DecoupledRigScale = 0.62f`**、**`DecoupledRigOffsetY = -26f`**（实机身高 **`~45px`**，占整屏 `~12.5%`），**除非特殊技能/形态机制需要变大，否则后续角色（剑士、槽位 3/4）一律严格沿用此尺寸，不得擅自放大！**
   - 敌人按此标准同比锚定（焦炭骸骨 `0.95f ≈ 41px`、提灯灵 `0.80f ≈ 44px`、地狱冥犬 `0.76f`、关底熔炉屠夫 `0.83f ≈ 68px`），北拱门内高锁定 **`54px`**。
6. **Godot 4.5 UI 与 MCP 核查避坑铁律（2026-12-13 血泪铭记！）**：
   - 凡涉及不确定的 Godot 4.5 节点属性、Theme 项或 API 行为，**务必先调 `godot-toolkit_godot-docs` MCP（`godot_get_class` / `godot_get_symbol` / `godot_search`）查证后再编码**，绝不凭记忆瞎猜！
   - `TextureRect` 动态加载高分辨率贴图时，**必须先设 `ExpandMode = IgnoreSize`（与 `StretchMode`），再赋 `Texture`，最后赋 `Position` 与 `Size`**（已收口为 `CreateSizedTextureRect` 安全模板），绝不能在对象初始化器里把 `Texture = ...` 写在 `ExpandMode` 之前，否则 Godot 会把 `Size` 强行撑爆成贴图原始像素尺寸！
   - 电影级柔和字影严禁滥用 `shadow_outline_size > 0`（Godot 4 里它会画出粗黑硬轮廓描边而非模糊发光）。
7. **编译与工具路径**：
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
- [x] **【高优美术专项】Act I 地图地板彻底重置 & 角色/门体比例定标（2026-12-12 实机验收定版！）**：
  - 全套重制为 **Style B1 精雕玄武石板体系**（[build_cemetery_road.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_cemetery_road.py) + [CemeteryEnvironment.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Combat/CemeteryEnvironment.cs)）：`512×232` 水平无缝大石板（阶梯岩层剥落、横向沉积肌理、阴刻残框、崩裂纹、碎石崩坑，彻底消除底部 `40px` 透视穿帮）+ 无损像素法线贴图 `road_25d_normal.png`（`CanvasTexture` 联动 4 盏摇曳 `PointLight2D` 火盆实时立体打光）；
  - 周边建筑同步换血：同色板重绘北缘矮石墙/石柱/尖矛铁围栏 `iron_fence_tile.png`、32-bit 阶梯砌石左右侧壁 `side_wall_tile.png`（彻底消灭 `ColorRect` 侧墙）、`36×14` 双层玄武石火盆基座 `brazier_stand.png`（精准承接 `brazier_flame.res` 原生三脚铁火盆）、4 种房间种子随机地表贴花（`floor_decal_0..3.png`），并对齐四向门框玄武石色且把北拱门内高拔高至 **`54px`**；
  - 全局实体比例定标（方案一实机终审）：主角微缩至 `0.62`（`~45px`）+ 全兵种同比 `×0.83`，同步校准枪口/抛壳/刀光/血条/火球/受击框，永久写入架构铁律供后续角色复用。
- [ ] **【后期氛围专项】枪口动态瞬光 + 持久战场留痕 + Foley 拟音**：
  - 开枪 `0.05s` `PointLight2D` 暖光照明、当前房内持久留存弹壳/血迹/爆痕、踏步碎石与弹壳叮当拟音 + 轻度古墓石室混响。
- [x] **【前端去 AI 味 · 阶段一完成】专属艺术 Logo + 黑屏冷开场 + 左翼画卷主菜单与古典墨染设置抽屉（2026-12-13 实机定版！）**：
  - [build_title_ui_assets.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_title_ui_assets.py) 锻造纯英文 3D 金属凿刻艺术 Logo `emberdown_logo.png`（贯通十字圣剑与残破玫瑰双环，无中文副标）、冷开场圣徽 `cold_open_emblem.png`、羽化暗金选中光带、鎏金菱锋星芒游标、无圆角墨染设置底幕与轻量 `142KB` 思源宋体 `NotoSerifSC-UI.ttf`；
  - [TitleScreenUi.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/TitleScreenUi.cs) & [GothicUiTheme.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/GothicUiTheme.cs) 实装 1.85s 纯黑零文字圣徽冷开场、方案 B 左翼画卷稳重展开态（彻底告别 PPT 飞字、`◆/—/·` 键盘符号、粗黑描边与圆角原生滑块卡片）以及可拖拽定制锻铁菱形滑块 + 窗口/全屏双选开关。
- [x] **【前端去 AI 味 · 阶段二完成】全前端 UI 视觉语言统一升级（2026-12-13 实机启动验证，0 警告 0 错误！）**：
  - 新增资产生产脚本 [Tools/build_gothic_ui_assets.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_gothic_ui_assets.py)，产出 14 张 2x~4x 精绘哥特 UI 资产至 `Assets/Sprites/UI/Gothic/`（`dossier_veil_left.png`、`modal_veil_panel.png`、`ornament_divider_center/left.png`、`icon_hp_drop.png`、`slot_frame_idle/selected.png`、`btn_plaque_{normal,hover,pressed,ember,disabled}.png`、`hud_vignette_hurt.png`、`boss_bar_backdrop.png`），并自动扫描全项目 `Scripts/**/*.cs` 将 [NotoSerifSC-UI.ttf](file:///d:/Godot/GodotProject/EmberDown/Assets/Fonts/NotoSerifSC-UI.ttf) 扩充为 **1,441 字全覆盖（605.5 KB）**，彻底消灭中文字体混排回退；
  - [GothicUiTheme.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/GothicUiTheme.cs)：补全 `CreateSizedTextureRect`、`CreateOrnamentIcon`、`MakeStretchedTextureBox`、`PanelModalVeil`、`PanelObsidianFrame`、`PanelSlotFrame`、`CreateCenterDivider`，修复 `CreatePixelIcon` 构造顺序，并将全站 `CreateGothicButton` 升级为 4 态哑光曜石精雕铭牌按钮（零粗黑描边）；保留 `StyleLabel` 专供世界空间浮字（伤害/前摇/脚下弹药）；
  - [CharacterSelectUi.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/CharacterSelectUi.cs)：移除半透明圆角方框、`♥/◆/‹/▸` 字符与硬描边，改用左翼无缝羽化墨纱 `dossier_veil_left.png` + 无框雕版宋体档案 + 哥特红晶微标 + 三武装曜石微盘；底部 4 枚锻铁护角鎏金槽位与右下齐平「启程」铭牌共享视觉地平线；
  - [PauseOverlay.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/PauseOverlay.cs)：淘汰原生 `HSlider` 与圆角紫框，改为与主菜单完全同源的古典墨染羽化底幕 + 定制锻铁菱形可拖拽音量滑块 + 窗口/全屏双选 + 精雕曜石按钮；
  - [DungeonChoiceModal.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/DungeonChoiceModal.cs)、[CombatHud.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/CombatHud.cs)、[DungeonMinimapHud.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/DungeonMinimapHud.cs)：全站清除 `CornerRadius` 圆角方框与 `◆/●/▸` 符号，进房横幅升级为羽化柔雾+双侧圣金光针，受击红边从 5px 硬框改为径向暗赤血晕 `hud_vignette_hurt.png`，Boss 血条升级为魂系底部浮空雾托极简条。
- [ ] **【美术与音频待续】选人定档图换血（待物色合适手绘 LoRA）+ 主菜单合成器 BGM**：
  - 选人界面海报（`poster_ash.png` / `poster_swordsman.png`）待物色更契合的手绘画风 LoRA 后重绘替换（详见第 5.5 节 2026-12-13 抽卡复盘）；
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

### 5.3 已知小瑕疵、核心玩法与地图设计深度复盘备忘（★ 留待新窗口静心深聊破局！）
1. **核心玩法「爽感与游戏特色」深度困惑备忘（2026-12-12 实机复盘记录）**：
   - **现状体感痛点**：虽然 Act I 流程闭环已跑通，但目前仍感觉「打不明白、打不舒服、没有独特游戏特色、单纯为了清完这波怪而刷」。
   - **已初步定位的 4 大病根**：① 2.5D 纵深 `212px` 配纯水平 `0°` 射击存在对轴折磨；② 庭院房间全为空地，缺乏障碍物/掩体/可打爆油桶/陷阱等场景战术互动；③ 枪、刀、闪避三键各打各的，尚未立起《EmberDown》独有的核心爽感主轴（如「枪挂余烬印记 → 快刀一刀殉爆回弹刷滚」、或「刀劈火球/极限弹反处决」、或「360° 自由瞄准 + 场景破坏连锁」）；④ 怪物仅有 3 种基础追击消耗品，缺少自爆连锁怪/破盾重甲兵/召唤祭司等爽点靶子，且开局前几房成长偏平。
2. **地图设计单调感初步诊断（2026-12-13 聊天备忘，暂不动工）**：
   - **3 大根因**：① 所有房间清一色完全相同的平底空矩形操场（缺掩体/裂谷/可破坏墓碑/炸药火盆等 6~8 套房间地形骨架模板）；② 横版 2.5D 视差舞台套俯视角四向进门存在轻微空间割裂感（北面是远山天空、南面是屏幕底边，四向切房容易像在复制粘贴的方格间传送）；③ 宝箱/篝火/商店/奇遇等功能房目前都在同一露天墓道内，未与战斗庭院拉开空间尺度与明暗气场（后续可考虑长廊 `1.5~2` 屏卷轴拉扯 vs 紧凑单屏决斗 vs 狭小室内祭坛/礼拜堂的松紧节奏）。
   - **后续策略**：等王精力充沛想聊设计时，用一次轻松聚焦的讨论把「核心爽感钩子 + 地图空间节奏」一起定调，再铺开新怪/新角色/后两章。
3. **数值平衡待修（王指定后期统一调）**：`M4ExplosiveMag`（[RelicRuntime.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Combat/RelicRuntime.cs)）在当前小数值下严重超模，待后期统一平衡时削弱并同步 [RelicData.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Data/RelicData.cs)。
4. **唯一启动黄字提示**：`StageCamera.cs` 把 `ProcessCallback = Camera2DProcessCallback.Physics;` 移入无参构造函数 `public StageCamera()` 即可消掉日志黄字。

### 5.4 2026-12-13 凌晨收工详尽交接账本（明日新窗口开局必读！）

> **本地仓库状态（未推送 GitHub）**：当前本地 `v0.1.3-dev` 包含两轮重磅增量——**① Act I Style B1 玄武石板与法线火光 + 全局 0.62 比例定标**、**② 全前端去 AI 味阶段一 + 阶段二（冷开场 / 主菜单 / 选人 / 暂停 / 弹窗 / HUD / 小地图全部落地）**。全项目已 `--import` 并通过 `dotnet build`（**0 警告 0 错误**），王明确今晚暂不 `git push`，等后续满意节点再统一提交推送。
> 本轮本地修改/新增文件清单：
> - 场景与比例：`Tools/build_cemetery_road.py`、`Assets/Sprites/Environment/Cemetery/{road_25d_tile,road_25d_normal,iron_fence_tile,side_wall_tile,brazier_stand,lock_gate,floor_decal_0..3}.png`、`Scripts/Combat/{CemeteryEnvironment,Projectile,RelicRuntime}.cs`、`Scripts/Dungeon/RoomDoor.cs`、`Scripts/Player/PlayerController.cs`、`Scripts/Enemy/EnemyController.cs`
> - 全前端去 AI 味 UI：`Tools/{build_title_ui_assets,build_gothic_ui_assets}.py`、`Assets/Fonts/NotoSerifSC-UI.ttf`（1,441 字）、`Assets/Sprites/UI/Title/*`、`Assets/Sprites/UI/Gothic/*`、`Scripts/UI/{GothicUiTheme,TitleScreenUi,CharacterSelectUi,PauseOverlay,DungeonChoiceModal,CombatHud,DungeonMinimapHud}.cs`

#### 选人界面定档图 ComfyUI 5 炉探索复盘（未覆盖项目内正式海报，产出全留档于 `E:\ComfyUI_windows_portable\ComfyUI\output\emberdown\`）
王反馈自敲定油画风主菜单 [poster_title.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/UI/Posters/poster_title.png) 后，早期 `Anima + 748cm_Paint` 跑出的 `poster_ash.png` / `poster_swordsman.png` 越看越违和。今晚在 ComfyUI（`http://127.0.0.1:8188/`，所有原工作流 `.json` 均未覆盖修改）完成了 5 炉风格探索，关键结论与避坑经验如下（新窗口直接复用，绝不重复踩坑）：
1. **查明主菜单油画原配方**：[poster_title.png](file:///d:/Godot/GodotProject/EmberDown/Assets/Sprites/UI/Posters/poster_title.png) 出自 `EmberDown_IL_油画风景.json`（`WAI-Nsfw-Illustrious-17` + `ill\画风\oil.safetensors` 触发词 `0ilstyle` + `DramaticLightingSlider 0.40` + `Detail_Tweaker 0.25` + `RealESRGAN_x2plus` 超分至 `1954×1116`）。
2. **第 1~2 炉（全古典油画 `EmberDown_IL_油画风景`, `oil=1.05`）**：
   - 留档：`ash_oil_poster_00001_.png`、`ash_oil_b2_poster_00001_/00002_.png`、`swordsman_oil_b2_poster_00001_/00002_.png`；
   - 评价：画风与主菜单 100% 同源，但人物斗篷/披风过于宽大厚重（且 `Illustrious` 画人物偏向西洋古典/欧美感）。
3. **第 3 炉（纯黑底极简图鉴 `EmberDown_Anima_正式版` + `Flat Color v3 @ 0.90`）**：
   - 留档：`ash_flat_v3_00001_.png`、`swordsman_flat_v3_00001_.png`；
   - 评价：砍掉大斗篷后剪影极利落，右侧三分构图极干净，但纯黑背景整体偏保守。
4. **第 4 炉（哥特大背景 × `Flat Color v3 @ 0.78`）**：
   - 留档：**`ash_hybrid_v1_00001_.png`**（种子 `809214942991023 / 972246976460629`）、`swordsman_hybrid_v1_00001_.png`（额外灰烬）、`swordsman_hybrid_v1_00002_.png`（剑士）；
   - **王的精准反馈与破案根因**：
     - 认可 **`ash_hybrid_v1_00001_.png`** 的整体方向，特别喜欢**暗红飘巾的画风质感**与左侧燃烧哥特教堂大背景；
     - 扣分点在于**人物边缘黑线勾勒太重**、且剑士带出明显欧美漫画风；
     - **已查明精确原因**：第 4 炉漏写了 `Flat Color v3` 官方双触发词中的 **`no lineart`**（负向也没写 `lineart, black outlines`），且误加了 **`Hades and Slay the Spire art style, bold graphic`** 导致《哈迪斯》式粗黑美漫勾边！同时实验验证：把纯黑底平面人物直接硬抠叠加到真油画背景会产生明显“贴纸感”。
5. **第 5 炉（日系回归 `kanzarin 0.55 + Flat Color v3 0.72 + 手部修复 0.35`）**：
   - 留档：`swordsman_anime_flat_00001_/00002_.png`；
   - 评价：日式二次元味道、握刀手势与幽青哥特教堂构图回来了，但误写 `petite` 配 `kanzarin` 把**剑士大姐姐画成了小萝莉**（笑）。
6. **后续选人定档图明确方向（暂缓，等找到合适手绘 LoRA 再开抽）**：
   - 物色一个**更有实体手绘/水粉/厚涂笔触、不粗黑勾边、且保住日系成熟美感**的画风 LoRA；
   - 提示词锁定规则：① 必写 `no lineart, lineless, soft painted edges` + 负向封杀 `lineart, black outlines, thick outlines, western comics, Hades`；② 保留第 4 炉的**右侧三分位 + 左侧哥特圣堂/云海大景 + 飘逸围巾 + 严禁大斗篷**；③ 剑士大姐姐严格锁定 **`tall mature woman, adult proportions, slender long body`**，**永久禁止写入 `petite`**！

### 5.5 2026-12-13 晚收工详尽交接账本（明日压缩/新窗口开局必读！）

> **本地仓库状态（`v0.1.4-dev`，未推送 GitHub）**：已在 `v0.1.3-dev` 基础上新增全套「路线 B 羊皮古卷横向命运星图 + 场景化星辰音效 + 破土升起大门 + 神谕圣堂」，全项目已刷新 `NotoSerifSC-UI.ttf`（**1,543 字 / 645.3 KB**）、完成 Godot `--import`、`dotnet build`（**0 警告 0 错误**）与实机 1280×720 渲染验证（`errors: []`）。

#### 本晚核心突破与审美血泪教训（务必牢记！）
1. **地图模式正式转向「《杀戮尖塔》横向路线博弈 + 破土大门」**：
   - 彻底告别原先 `5×5` 空矩形来回跑图，改为 **11 列横向水平展开**（**众生平等，地狱/人间/天堂无上下尊卑**）→ 战斗完/搜刮完自动展卷选路 → 选定落印后**专属哥特大门从地底震屏破土升起**，大幅降低多张大地图制作负担、同时把仪式感与博弈爽感拉满。
2. **美术路线 3 轮迭代复盘（70 分 → 90 分关键一跃！）**：
   - **v1（暗画 × 塑料圆牌糖果色矢量图标，70 分）**：被王一针见血指出“很 AI、像占位符，且把《万魔殿》单纯当成了背景壁纸”；
   - **v2（暗画 × `Qwen-Image 2.1` GPU 手绘暗古铜金属纹章 + 提灯 Shader）**：单看纹章很精致，但**暗古铜图标落到暗古铜《万魔殿》上导致图底对比度崩塌**，且写实 AI 金属小图缩到 `28px` 反而显网游低级；
   - **v3 定调（路线 B · 90 分认证！）**：采用 **`Tools/build_starmap_parchment_v3.py`** —— 将百年公版 **John Martin《万魔殿》+ Gustave Doré《暴风中的受难灵魂》** 转为 **16 世纪暖褐铜版蚀刻水印** 柔和印入**泛黄焦边羊皮古卷**，前景采用**自研沾水羽笔引擎绘出的纯黑粗犷手绘涂鸦图标**（零 AI 金属反光！仅在精英/血月/Boss 点睛朱砂红、宝箱/神谕/篝火轻染古金水彩）+ **手绘黑墨断续虚线 & 朱砂红墨已行血径 & 0°→360° 鲜红落印**！图底对比度核爆级鲜明，独立游戏高级作者味拉满！
3. **音频大获好评（永久保留核心配方！）**：
   - **`Tools/build_starmap_audio.py`** 合成 10 条 44.1kHz WAV 并全部登记进 [SfxFactory.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Utils/SfxFactory.cs) + [AudioManager.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Autoloads/AudioManager.cs)（`PlaySfxPitched` / `StartAmbientLoop` / `StopAmbientLoop`）：王非常喜欢选取不同地图时的分幕音色与小调星音，未来 Act II 炼狱 / Act III 天堂严格沿用此分幕音频主题架构扩展！

#### 本晚新增 / 修改核心文件清单
- 资产与工具：`Tools/build_starmap_parchment_v3.py`（当前现役路线 B 羊皮卷+沾水羽笔涂鸦管线）、`Tools/build_starmap_audio.py`、`Tools/build_starmap_assets.py`（v1 留档）、`Tools/build_starmap_crests_comfy.py`（v2 Qwen GPU 实验留档）、`Assets/Sprites/UI/StarMap/*`、`Assets/Audio/Sfx/{starmap_*,door_rise}.wav`、`Assets/Fonts/NotoSerifSC-UI.ttf`（1,543 字）。
- 代码：`Scripts/Dungeon/{ActMapGraph,ActMapGenerator,DungeonTypes,RoomDoor,DungeonSessionController}.cs`、`Scripts/UI/{ActStarMapUi,DungeonChoiceModal,CombatHud,PauseOverlay}.cs`、`Scripts/Utils/SfxFactory.cs`、`Scripts/Autoloads/AudioManager.cs`。

### 5.6 2026-12-14 晚收工定版总账（`v0.1.5` 小版本 · 已提交推送 GitHub）

> **全量校验状态**：全部新星图、9 座彩绘哥特大门纹理与字体均已 Godot `--import`、`NotoSerifSC-UI.ttf` 已刷新至 **1,573 字（657.0 KB）**、`dotnet build` **0 警告 0 错误**、实机 Vulkan 全 9 门同屏渲染 `errors: []`；本地 ComfyUI 已关闭，显存全额释放；**破土大门视觉与动效问题今日圆满收官！**

#### ① 命运星图 2026 前沿手绘触感升级（[ActStarMapUi.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/ActStarMapUi.cs) + [ActMapGraph.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Dungeon/ActMapGraph.cs) + [build_starmap_parchment_v3.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_starmap_parchment_v3.py)）
- **二阶弹簧微交互引擎（`Spring1D` / `Spring2D`）**：
  - `0.26s` 从左至右水波显墨展开（全程 0 延迟可抢点）；
  - 悬停节点离纸弹簧抬升 + 光标朝向微倾 + 纸底炭褐柔影；
  - 磁吸弹簧**焦边浅羊皮便笺浮卡**（`parchment_tooltip_card.png`）跨节点惯性微倾丝滑滑移；
  - 上下游全链路聚焦隔离（`ActMapGraph.GetConnectingNodes`）：悬停任意远期节点同步照亮上游必经路与下游子树。
- **100% 纸面原生去 AI 味**：
  - 右下角黑蓝按钮替换为 **立体熔蜡朱砂火漆印章**（`wax_seal_close.png` / `wax_seal_close_hover.png`，王反馈“浮雕感出来了！”）；
  - 补全 **6.5 FPS 沸腾手绘引导圈（Boiling Line）**、**已踏破朱砂红叉**（`node_cleared_mark.png`）、落印纸纤维洇墨涟漪、左下 16 世纪铜版风玫瑰、罗马数字 `I ~ XI` 步数刻度。
- **2026《杀戮尖塔 2》同款「纸面右键手绘规划路线」**：
  - 按住右键可在羊皮卷上以速度压感自由画线（同幕自动记忆），`[C]` 切朱砂红墨/铁胆黑墨，双击右键/中键/「拭去笔迹」（`quill_icon.png`）一键清空。
- **已记账待细调小项**：① 星图字体选型后续需斟酌替换；② 右键手绘宽墨晕处有轻微圆点叠加感，后续改为纯平滑连续墨带。

#### ② 9 座破土升起哥特大门 · 专属色彩 32-bit 建筑 + 四拍破土演出 + 高清 Q 版门扉幻象（[build_gothic_gates.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_gothic_gates.py) + [bake_chosen_portal_doodles.py](file:///d:/Godot/GodotProject/EmberDown/Tools/bake_chosen_portal_doodles.py) + [RoomDoor.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Dungeon/RoomDoor.cs)）
- **9 房型专属色彩建筑与像素法线贴图（王评 95 分底子！）**：
  - 全部 9 座大门（`Assets/Sprites/Environment/Gates/gate_{kind}{,_normal,_emissive,_portal_mask}.png`）均采用纯正哥特双心尖拱 + 深黑拱心石雕图腾 + 32-bit `CanvasTexture` 实时法线打光；
  - 打破全员黑铁，按房型定制专属材质色板：**篝火（暖金明亮砂岩+双火盆）**、**精英（深凝血红曜石+荆棘双角恶鬼）**、**神谕（苍白象牙大理石+金缮圣纹）**、**Boss（万魔殿焦黑双塔+熔岩裂脉）**、**黑市（孔雀青铜+幽青悬灯）**、**宝箱（鎏金古石）**、**血月（暗酒红玄武）**、**奇遇（幽紫晶岩）**、**战斗（冷玄武银铁）**。
- **双层破土裂岩 + 四拍电影级破土动效（`~1.38s`）**：
  - `gate_fissure_back.png` + 主题色 `gate_fissure_glow.png` + 前层翘起碎石唇 `gate_fissure_front_lip.png`（带法线）真实夹住门脚；
  - Beat 0 地裂渗光与碎石抖跳 → Beat 1 三段重石磨蚀顿挫顶升 + `X` 轴高频微颤 + 弹跳玄武碎石/遮缝尘烟/星火三层粒子 → Beat 2 过冲重锚砸地落锁 + 重震屏 + 左右贴地冲击尘波 → Beat 3 铭文爆亮、异界门幕从中缝撕开、门前专属 **`PointLight2D`** 实时泼光洗亮门前法线玄武石板！
- **门扉活体手绘简笔画幻象（★ 王提议冲 100 分的独家灵魂设计！）**：
  - 完整保留饱满浓郁的红/金/苍白/幽青发光涡流门幕底色，并在其上叠加 3 帧动态黑墨手绘幻象；
  - 针对王挑出的 5 座重点门先经 A/B/C/D 翻牌锁定构图参考（归档于 `Tools/raw_cache/chosen_portal_doodles/`），随后采纳王实机审片的两条决定性美术铁律——**① 拒绝 3× 高清贴纸感（Mixel），全部回归原生 1× 32-bit 像素网格；② 告别透底镂空线稿，全员采用与王最满意的精英门同款的「32-bit 实体上色 + 铁胆黑墨收边 + 主题柔光外晕」**，由星喵直接在 [build_gothic_gates.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_gothic_gates.py)（新增 `paint_poly` / `paint_ellipse` / `paint_line` / `fg` 点睛彩绘层）中为全部 9 门完成高反差暗黑哥特实色涂装：
    - **精英门 (`Elite`)**：王满分标杆（100% 保持原样）——纯黑弯月大角火焰剪影 + 炽白斜挑邪眼与锯齿狂笑；
    - **篝火门 (`Campfire`)**：古典圣母深靛蓝头纱（与暖橙门幕互补高反差）+ 暖瓷柔肤微笑 + 纤细星冠光环 + 象牙滴蜡圣烛；
    - **神谕门 (`Oracle`)**：霜白银影四翼天使羽翼 + 珍珠白杏仁圣瞳 + 皇家蓝宝石虹膜 + 蓝晶星饰；
    - **黑市门 (`Shop`)**：丝绒暗紫大尖顶兜帽 + 软萌暖肤金瞳眨眼 + 暖棕革红绳大钱袋与黄金古币；
    - **普通战斗 (`Combat`)**：寒钢古金红柄交叉双宽剑 + 暖象牙实色裂纹骷髅 + 纯黑桃心左眼窝 & 圆右眼窝；
    - **血月 (`BloodTide`)** 苍白实心弯月+鲜红血泪+焦黑鬼手 / **宝箱 (`Treasure`)** 深红木鎏金箍+白羽翼 / **奇遇 (`Event`)** 月白哭脸×曜黑金笑双面假面+古金问号 / **Boss (`Boss`)** 焦黑熔炉铁盔+熔金尖冠+三道黑铁炉栅喷火！
  - 全部 9 座门均已由 [build_gothic_gates.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_gothic_gates.py) 统一产出原生 `1×` 彩绘 3 帧精灵表，实机 Vulkan 三组全 9 门同屏校验（`Campfire/Elite/Oracle`、`Combat/Shop/BloodTide`、`Treasure/Event/Boss`）全部清晰扎实、零错误！

### 5.7 2026-12-15~16 深夜重磅战果与明日新窗口接续总账（已推送 GitHub 小版本 **`v0.1.6`**！）

> **当前工程健康度**：`Assets/Sprites/Enemies/` 累计新增 **46 张** 32-bit 精灵表（6 只满配小怪 30 张 + 守棺苦行王/浮游炮/西撒墓碑 16 张）+ `Assets/Fonts/NotoSerifSC-UI.ttf` 刷新至 **1,623 字（678.0 KB）** + 全量 `--import` 完成 + `dotnet build` **`0 警告 0 错误`** + 实机 Vulkan `--boss` / `--dungeon` 均 **`0 ERROR / 0 WARNING / 0 LEAK`**（`StageCamera.cs` 唯一历史启动黄字已消除！）。

#### ① 彻底根治怪物「太空步 / 倒着走」与「果冻歪头动效」
- [EnemyController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Enemy/EnemyController.cs) 重构为标准 6 态动画状态机（`Idle / Move / Telegraph / Charge / Attack / Hurt` + 独立不阻塞结算的 `AnimatedSprite2D` 专属死亡演出）：
  - **太空步根治铁律**：移动/绕侧翼/远程后撤时朝向严格绑定剥离击退后的**真实水平位移速度**（带 `0.14s` 防鬼畜转向滞回），仅在站稳待机、冲锋前摇或攻击锁定瞬间面向玩家；静止/撞墙/受击退时自动切回 `Idle` / `Hurt` 杜绝脚底打滑空转；
  - 彻底清除转身果冻挤扁、破土压扁拉长与走路像素歪头旋转；
  - 修复 `StageCamera.cs`（把 `ProcessCallback = Physics` 移入构造函数），消除历史唯一启动黄字。

#### ② 跑通「星喵 × 夕娜」双线程真·并行协作工作流
- 通过项目内文件锁协作板 [COOP_BOARD.md](file:///d:/Godot/GodotProject/EmberDown/COOP_BOARD.md) + 内置浏览器直连 `http://127.0.0.1:3080/`（夕燃 Harness）的 `GodotProject` 专属协作会话 **`协作升级血墓剑骸五态配置`**，星喵负责架构契约与 1× 原生美术工坊，夕娜作为并行执行子代理负责 C# 状态机/AI 机制/地牢刷怪池/图鉴脚本接线，已丝滑完成 Round 1 & Round 2 双轮并行零冲突合流（现阶段暂不处理新音效，先专注主体）。

#### ③ Act I 6 只满配 5 态怪物全线实装（★ 获王实机「Demo 满分」认证！）
1. **CreativeKind 血月余烬双标杆**（原始备份于 `d:\Godot\GodotProject\Assets\CreativeKind\`，管线 [build_enemies_creativekind.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_enemies_creativekind.py)）：
   - **`skeleton_ranged` 灰烬死灵**（`112×116`, `0.85×`）：`necro_{idle8,move8,attack13(F8星芒发弹),hurt5,death9(化灰)}.png`；
   - **`hell_hound` 血月狂战魔**（`84×80`, `1.25×`）：全套重绘为血月猩红/炽金火焰剑锋 + 冷锻铁甲，`nightborne_{idle9,run6,attack12(F9巨幅Smear重斩),hurt5,death23(F12黑洞爆裂)}.png`。
2. **自研统一暗黑哥特工坊内核** [Tools/enemy_art_lib.py](file:///d:/Godot/GodotProject/EmberDown/Tools/enemy_art_lib.py)（《血月哥特主色板》+ 立体受光肢体 + 巨幅硬边 Smear + 噪点像素余烬化灰溶解 + Mixamo 2D 步态曲线）产出 **4 只全原创 5 态怪物**并接入 Act I 地牢实战（[DungeonSessionController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Dungeon/DungeonSessionController.cs)）：
   - **`zombie_melee` 血墓剑骸**（`96×84`, `0.88×`, 王评 9 分标杆 · [build_enemy_blood_skeleton.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_enemy_blood_skeleton.py)）：锋利双角铁盔+苍白颌骨+Mixamo 阔步持剑+F7 巨幅 Smear 重劈+裂甲化灰；
   - **`bell_penitent` 吊钟苦刑徒**（`112×96`, `0.86×` · [build_enemy_bell_penitent.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_enemy_bell_penitent.py)）：无头巨铁裂纹古钟+熔铁撞槌；**正面普通子弹免伤格挡（`铛!`）**，逼玩家翻滚绕背或 M9 快刀/暴击敲出 **`2.4s` 破钟硬直（`破钟!` 全伤 `+1`）**，F8 巨钟砸地声波 2 伤，死亡裂钟翻倒血魂化灰；
   - **`cinder_cage` 衔火殉道笼**（`96×88`, `0.92×` · [build_enemy_cinder_cage.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_enemy_cinder_cage.py)）：四足高拱蛛节铁骨刑具+笼内痛苦火心+3 只探缝枯手；脆皮 `5 HP` 高速蛛奔，**死亡 F5 铁笼撑爆触发 `78×48px` `6` 伤 AOE 连锁殉爆**炸飞周围小怪（可连环引爆清屏！）；
   - **`flayer_seraph` 千眼裂骸鞭魔**（`208×96` 对称宽画布零偏移, `0.86×` · [build_enemy_flayer_seraph.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_enemy_flayer_seraph.py)）：浮空骨刺脊柱+6 根外翻苍骨肋翼+胸口血瞳+无面垂颅断圣环；中距拉扯，F7 甩出跨屏 `95px` 窄 Y 轴双绞血焰骨鞭抽击。
3. **动态图鉴工坊**：[build_monster_bestiary_gifs.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_monster_bestiary_gifs.py) 已产出全员 8 角色玄武石板 37 张无花屏 128 色 GIF（Artifact `monster_bestiary.md`）。

#### ④ Round 3 战果：Act I 关底首领「守棺苦行王」双形态初版全实装（★ 含王实机试玩反馈与明日接续重点！）
- **终极美学概念定案（道具叙事完全闭环！）**：
  - 彻底推倒旧版菜刀 `raw_brute_boss.jpg`；改用 **32-bit 实机画风锚点图 (`style_anchor_32bit.png`) × 网页版 Nano Banana 3** 锁定四件套 32-bit 母版（原始母版归档在本地未上传的 `Tools/raw_cache/boss_coffin_king_masters/final_locked/`）：
    - **一体化道具闭环**：**十字架本身就是那口氧化绿锈青铜棺材**（P1 手持拖砸兵器 → 50% 爆甲升空化作独立悬浮十字炮台 → 0 HP 垂直天降挤爆血肉、永久歪斜矗立战场化作永眠墓碑！），同一顶黑铁锯齿王冠面盔（P1 完好 → P2 崩碎半面 → 墓碑脚下熄灭）。
- **已落地全部文件（星喵 × 夕娜 Round 3 并行零冲突合流）**：
  - **16 张 0 裁边精灵表**：[Tools/build_boss_coffin_king_sheets.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_boss_coffin_king_sheets.py) 产出 `coffin_king_p1_{idle8,walk8,cleave12,slam12,charge4,break10}.png`、`coffin_king_p2_{idle8,move8,lash12,beam_charge8,beam_fire6,collapse6}.png`（对称 `224×168`，脚底 `y=148`）与 `coffin_turret_{idle6,charge6,fire6,tomb_slam8}.png`（`128×144`，接地 `y=128`）；
  - **双形态 6 技能与独立系统**：[Scripts/Enemy/EnemyController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Enemy/EnemyController.cs)（`182 HP`、`91 HP` 锁血不可跳过 1.0s 爆甲）、[Scripts/Enemy/BossChestBeam.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Enemy/BossChestBeam.cs)（1.15s 蓄能预警走廊 → 1.15s 四层像素激光 X 轴 `0.22s` 灼烧帧伤，联动 `PlayerController.ReceiveBeamTick` 与 `HealthComponent.TakeDamage(..., invulnOverride)`）、[Scripts/Enemy/BossCoffinTurret.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Enemy/BossCoffinTurret.cs)（独立悬浮十字天罚炮台 + JOJO 西撒式天降砸爆血肉立碑导演）、[Scripts/Main/MainController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Main/MainController.cs) & [DungeonSessionController.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/Dungeon/DungeonSessionController.cs)（新增 **`-- --boss` 1 秒直进 Boss 房调试参数** + Boss 死后清空杂兵弹幕并延迟 `2.75s` 播完西撒墓碑再弹结算）、[CombatHud.cs](file:///d:/Godot/GodotProject/EmberDown/Scripts/UI/CombatHud.cs)（双形态血条名）、[Tools/build_monster_bestiary_gifs.py](file:///d:/Godot/GodotProject/EmberDown/Tools/build_monster_bestiary_gifs.py)（45 张全员动态 GIF）。
- **★ 王 2026-12-16 00:06 实机 1 分 18 秒试玩核心评价（明日新窗口必读！）**：
  - **👍 做得很好的地方**：最后的 **JOJO 西撒式天降圣棺砸死并永久立碑** 演出很赞；6 只常规/奇异小怪的实机体感已达 Demo 满分；整套框架与双形态代码、X 轴帧伤系统、浮游炮、西撒终结状态机均 100% 稳定零报错。
  - **🔧 暴露的核心痛点（美术与 P2 表现）**：
    1. **走路动画僵硬搞笑 / 像平移**：目前 Boss 的 16 张表是从单张静态定妆图分件微晃生成，**P1 双腿没有真正交替迈步**，走起来仍像旧版切菜熔炉屠夫一样搞笑；**P2 像「经费不足在平移」**。
    2. **P2 演出与招式密度偏少**：当前 P2 本体仅有触须二连扫 + 6.8s CD 胸炮，中间长时间干瘪平移，浮游十字棺也仅单点落圈。

#### ⑤ 明日新窗口精准接续队列
1. **【首要接续】Boss 美术帧动画替换 / P2 经费大扩容（两条路选其一或结合！）**：
   - **路线 A（王明日自找优质 32-bit 暗黑像素 Boss 动画素材包）**：优先找自带原生逐帧 **Walk（真实迈步）/ Attack / Cast / Death** 的高质量暗黑哥特或克系 Boss 精灵表（类似 CreativeKind `NightBorne` / `Necromancer` 同级画质），直接套用咱们已写完的双形态状态机 + 血月余烬重着色管线 + 西撒墓碑终结演出，10 分钟即可彻底治愈切片平移感！
   - **路线 B（深化现版「守棺苦行王」机制与表现）**：P2 彻底干掉长距离平移改为 **「血渊潜地 · 裂地破土突袭」** + 新增 **「裂地骨刺触须连刺波」** + **全屏血月暗角压阵 X 轴胸炮大招** + **浮游十字棺三连追击天罚 & 十字四向圣焰波**；P1 补真实双腿迈步（或用网页版 Nano Banana 3 补 3~4 张真换姿势关键帧）。
2. **【其次高优】Act I 命运星图密度、刷怪波次配比与数值节奏细化**（结合已成型的 6 种特性小怪 + 关底 Boss，设计「火笼+剑骸」爆破组合与「吊钟+鞭魔」前后压制波次）。
3. **【后续主线队列】**：新怪物与 Boss 专属音效矩阵（夕娜后续补音，切记同步 `SfxFactory.KnownWavFiles`）、星图字体与右键墨带微抛光、选人立绘换血（5.4 节配方）、Phase 2「剑士」可玩化、`M4ExplosiveMag` 削弱平衡与合成器 `title_bgm`。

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
