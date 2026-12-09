<div align="center">

# EMBER DOWN

**暗黑哥特 32-bit 像素风 2.5D 硬核动作肉鸽 · Godot 4.5 (.NET / C#)**

[![Godot Engine](https://img.shields.io/badge/Godot-4.5.1%20Mono-478CBF?logo=godotengine&logoColor=white)](https://godotengine.org/)
[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Demo Release](https://img.shields.io/github/v/release/ignite661/EmberDown?label=Demo%20Release&color=8b1e24)](https://github.com/ignite661/EmberDown/releases/latest)

<p>
  <img src="Assets/Sprites/UI/Posters/poster_ash.png" alt="Ash Poster" width="49%" />
  <img src="Assets/Sprites/UI/Posters/poster_swordsman.png" alt="Swordsman Poster" width="49%" />
</p>

</div>

---

## 简介

**EmberDown** 是一款基于 Godot 4.5.1 (C# / `net8.0`) 开发的原创暗黑哥特 2.5D 动作肉鸽原型（`640×360` 逻辑画布，硬像素渲染 + 原生分辨率海报 UV 着色器）。

核心探索与战斗框架采用 **「以撒式实体门网格地牢 × 并行刷怪轨道 × 重局内构筑」**：在 2.5D 血月冥墓中推开四向哥特石门推进全层，利用主/副枪械、快刀断换与严格无敌帧战术翻滚突破尸潮与关底首领。

---

## 下载试玩 Demo（Windows x64）

前往 [**Releases 页面**](https://github.com/ignite661/EmberDown/releases/latest) 下载最新的 `EmberDown_Demo_Win64.zip`：

1. 将整个压缩包 **全部解压** 到任意目录（`EmberDown.exe` 需与 `data_EmberDown_windows_x86_64` 同级）。
2. 双击 `EmberDown.exe` 直接游玩，已自包含 `.NET 8` 运行时与 `.pck` 资源，无需安装 Godot 或任何依赖。

---

## 当前 Demo 亮点 (`v0.1.0-demo`)

- **Act I · 血月冥墓网格地牢**：每次开局随机生成 `5×5` 网格 10 间连通房（起始 / 普通清剿 / 32s 血月限时潮汐 / 精英 / 金色遗物宝箱 / 篝火 / 黑市商店 / 暗黑奇遇 / 熔炉屠夫 Boss）。已清房自动移速 `+35%`，并支持 `Tab` 展开小地图一键瞬移回溯。
- **「灰烬」三槽武装与硬核动作手感**：
  - 主武器 **M4A1 步枪** / 副武器 **USP-S 消音手枪**（无限备弹高爆头）/ 特殊武器 **M9 军用匕首**（零消耗高击退、35% 暴击、可瞬间打断换弹）。
  - 专属 **战术翻滚**（`0.34s` 动作 / 前 `0.195s` 严格无敌帧可滚穿弹幕 / `1.15s` 冷却），配贴身脚下弹药/换弹/冷却微条与 20 通道真枪及爆头音效。
- **双生手绘角色界面**：实装 **「灰烬」** 与 **「剑士」**（开发中）实体丙烯手绘海报 + 原生 UV 呼吸与星尘余烬粒子，以及剑士 32-bit 6 帧待机预览。
- **32-bit 敌群与首领**：焦炭骸骨、灰烬提灯灵、地狱冥犬（伏地高速扑击）、关底 Boss **熔炉屠夫**（过载蓄力重装冲锋），配 `0.85s` 地面裂土预警与清房全图金币磁吸。

---

## 键位操作

| 按键 | 功能 |
| :--- | :--- |
| `W` `A` `S` `D` / 方向键 | 2.5D 八方向移动 |
| `J` / 鼠标左键 | 主/副武器射击（按住锁定朝向，支持风筝走射） |
| `K` / 鼠标右键 | M9 军用匕首斩击（高击退，可瞬间打断换弹） |
| `Shift` / `Space` | 战术翻滚（严格无敌帧，可滚穿弹幕） |
| `R` | 手动换弹 |
| `Q` / `1` / `2` | 切换主/副武器（M4A1 / USP-S） |
| `E` | 房间内交互（篝火 / 金色宝箱 / 黑市 / 奇遇石碑） |
| `Tab` | 展开 / 收起地牢小地图（点击已清房间一键瞬移） |
| `Esc` | 暂停菜单 / 音量调节 / 返回 |
| `F11` | 切换全屏 / 窗口模式 |

---

## 本地构建与运行

- **引擎**：[Godot 4.5.1 (.NET / Mono)](https://godotengine.org/)
- **SDK**：.NET 8.0 SDK

```bash
# 编译 C# 工程
dotnet build EmberDown.csproj

# 使用 Godot 4.5.1 Mono 编辑器打开 project.godot，或命令行导出 Windows Release：
Godot_v4.5.1-stable_mono_win64_console.exe --headless --path . --export-release "Windows Desktop"
```

---

## 开发档案与设计文档

- [开发进度与架构总档案 (PROGRESS.md)](PROGRESS.md)
- [Act I 地牢探索、刷怪导演与局内构筑蓝图 (DESIGN_ACT1_DUNGEON.md)](DESIGN_ACT1_DUNGEON.md)
