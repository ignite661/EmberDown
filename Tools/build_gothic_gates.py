"""
EmberDown · 32-bit 哥特破土大门资产工坊 v2（尖拱教堂建筑剪影 + 深槽宝石浮雕 + 9 房型专属色彩材质 + 像素法线图 + 发光符文层 + 门洞遮罩 + 双层地裂）：
- 彻底杜绝梯形平顶与圆墩隧道感：全部 9 座大门采用纯正哥特双心尖拱（Gothic Pointed Lancet Arch）+ 陡峭尖顶山花/十字尖塔收尾；
- 拱心石雕刻深邃黑曜凹槽，令与命运星图 1:1 呼应的 9 枚发光石雕图腾（双剑/血月/问号/暖焰/古币/宝箱冠/全视圣瞳/恶鬼双角/熔炉巨首）如宝石般锐利跳脱；
- 精细调校 9 套高雅暗黑材质色板（告别粉红，让精英呈现深凝血暗红曜石+灼橙边缘、血月呈现暗酒红玄武、篝火呈现暖金明亮砂岩、神谕呈现苍白金缮大理石！）。
"""

import math
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image, ImageDraw

PROJECT_DIR = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_DIR = PROJECT_DIR / "Assets" / "Sprites" / "Environment" / "Gates"
CEMETERY_DIR = PROJECT_DIR / "Assets" / "Sprites" / "Environment" / "Cemetery"
SCRATCH_DIR = Path(
    r"C:\Users\Administrator\.gemini\antigravity\brain\34ede8de-2f04-458d-aff2-f4f36b3a998a\scratch"
)
OUT_DIR.mkdir(parents=True, exist_ok=True)
SCRATCH_DIR.mkdir(parents=True, exist_ok=True)


def hex2rgb(h: str):
    h = h.lstrip("#")
    return tuple(int(h[i : i + 2], 16) for i in (0, 2, 4))


BAYER4 = (
    np.array(
        [
            [0, 8, 2, 10],
            [12, 4, 14, 6],
            [3, 11, 1, 9],
            [15, 7, 13, 5],
        ],
        dtype=np.float32,
    )
    / 16.0
    - 0.5
)


def make_noise(h: int, w: int, sigma: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    raw = rng.standard_normal((h, w)).astype(np.float32)
    sm = gaussian_filter(raw, sigma=sigma)
    mn, mx = sm.min(), sm.max()
    return (sm - mn) / max(1e-6, mx - mn)


# ═══════════════════════════════════════════════════════════════════════════
# 9 种房型专属 8 阶高级 32-bit 材质色板（零粉嫩、纯正暗黑奇幻高辨识度！）
# ═══════════════════════════════════════════════════════════════════════════
PALETTES = {
    "combat": {
        # 冷玄武古墓石 + 银蓝钢棱
        "stone": ["#090c1a", "#12172b", "#1c2440", "#283357", "#384773", "#506394", "#7086b8", "#9cb2de"],
        "trim":  ["#0d1120", "#1f283d", "#3d4e70", "#7288b2", "#bacceb"],
        "glow_lo": "#386bb8", "glow_mid": "#72b4f5", "glow_hi": "#e0f4ff",
        "size": (92, 96), "tier": "lancet", "seed": 201,
    },
    "bloodtide": {
        # 暗酒红血月玄武石（深紫酒红，绝不发粉！）
        "stone": ["#12050c", "#210a16", "#331020", "#4a172c", "#632038", "#802d44", "#a34454", "#cc6b6e"],
        "trim":  ["#17050a", "#380d18", "#6b1728", "#ab2538", "#f05862"],
        "glow_lo": "#850d20", "glow_mid": "#e0243d", "glow_hi": "#ff9e96",
        "size": (92, 96), "tier": "lancet", "seed": 202,
    },
    "event": {
        # 神秘深渊紫晶板岩 + 幽紫星芒
        "stone": ["#0d081c", "#191033", "#261a4d", "#37266b", "#4c378c", "#664fb0", "#8770cf", "#b49fed"],
        "trim":  ["#140c29", "#2f1e59", "#553894", "#8a66d1", "#cdb3ff"],
        "glow_lo": "#5320ab", "glow_mid": "#9d5cff", "glow_hi": "#ebd6ff",
        "size": (92, 96), "tier": "lancet", "seed": 203,
    },
    "campfire": {
        # 王指定：温暖明亮！炉火烘烤暖金砂岩 + 亮琥珀石面 + 双顶跃焰火盆
        "stone": ["#211008", "#3d2010", "#5e351a", "#824f26", "#a86d36", "#cf914c", "#ebba6c", "#ffe09e"],
        "trim":  ["#301607", "#663110", "#ab581d", "#e88f33", "#ffd97d"],
        "glow_lo": "#c9440e", "glow_mid": "#ff8f26", "glow_hi": "#fff3b0",
        "size": (98, 98), "tier": "sanctuary", "seed": 204,
    },
    "shop": {
        # 沧桑孔雀青铜 + 幽蓝鬼火悬灯 + 古金饰带
        "stone": ["#061217", "#0d222c", "#153645", "#1f4e61", "#2c6a80", "#408a9e", "#61b0bf", "#94d6de"],
        "trim":  ["#1a140a", "#423318", "#785d29", "#b89342", "#f2d680"],
        "glow_lo": "#0f7075", "glow_mid": "#32d6c8", "glow_hi": "#c7fff7",
        "size": (98, 98), "tier": "sanctuary", "seed": 205,
    },
    "treasure": {
        # 暖象牙古石 + 灿金古铜重雕华盖
        "stone": ["#1c140a", "#342614", "#4f3b21", "#6d5431", "#8c7046", "#b09362", "#d4b986", "#f5e0b3"],
        "trim":  ["#2e1c05", "#6e460a", "#b37614", "#ebae2a", "#fff29c"],
        "glow_lo": "#b87209", "glow_mid": "#ffc933", "glow_hi": "#fff8c7",
        "size": (98, 98), "tier": "sanctuary", "seed": 206,
    },
    "oracle": {
        # 稀世神谕圣堂：洁白象牙大理石 + 苍古金缮圣纹 + 全视圣瞳！
        "stone": ["#29252e", "#46404a", "#67606b", "#8c848d", "#b0a8ae", "#d0c9ca", "#ece6e1", "#fffdf7"],
        "trim":  ["#4a3410", "#8c661c", "#cf9d34", "#f5d264", "#fff8c4"],
        "glow_lo": "#c99018", "glow_mid": "#ffe270", "glow_hi": "#ffffff",
        "size": (106, 104), "tier": "oracle", "seed": 207,
    },
    "elite": {
        # 王指定：血红压迫！深凝血赤曜石（深暗血影 → 烈血猩红 → 灼热赤金高光，绝不发粉！）
        "stone": ["#170305", "#2c060a", "#470a10", "#660f16", "#87171d", "#ad2424", "#d13f2e", "#f2744b"],
        "trim":  ["#100305", "#24070b", "#420d13", "#70161e", "#b5282c"],
        "glow_lo": "#940810", "glow_mid": "#ff242c", "glow_hi": "#ffd6a8",
        "size": (106, 104), "tier": "elite", "seed": 208,
    },
    "boss": {
        # 关底万魔殿·熔炉双塔巨门：极暗焦炭火山岩 + 滚烫白金熔岩脉 + 血金锯齿铁冠巨角！
        "stone": ["#080406", "#140a0e", "#221117", "#341920", "#4a232a", "#633238", "#82474a", "#ab6a65"],
        "trim":  ["#1a0705", "#471309", "#8a2610", "#d94f18", "#ffb342"],
        "glow_lo": "#b01808", "glow_mid": "#ff6014", "glow_hi": "#fff3a6",
        "size": (126, 114), "tier": "boss", "seed": 209,
    },
}


def compute_normal_map(height: np.ndarray, alpha_mask: np.ndarray, strength: float = 3.4) -> np.ndarray:
    h_sm = gaussian_filter(height.astype(np.float32), sigma=0.55)
    gy, gx = np.gradient(h_sm)
    nx = -gx * strength
    ny = -gy * strength
    nz = np.ones_like(h_sm)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nx, ny, nz = nx / ln, ny / ln, nz / ln
    flat = alpha_mask <= 0
    nx[flat] = 0.0
    ny[flat] = 0.0
    nz[flat] = 1.0
    return np.stack(
        [
            np.clip((nx * 0.5 + 0.5) * 255.0, 0, 255),
            np.clip((ny * 0.5 + 0.5) * 255.0, 0, 255),
            np.clip((nz * 0.5 + 0.5) * 255.0, 0, 255),
        ],
        axis=2,
    ).astype(np.uint8)


def draw_pixel_line(canvas: np.ndarray, x0: float, y0: float, x1: float, y1: float, val: float, thickness: float = 1.0):
    H, W = canvas.shape
    steps = max(2, int(math.hypot(x1 - x0, y1 - y0) * 2.5))
    r = max(0.5, thickness * 0.5)
    for i in range(steps + 1):
        t = i / float(steps)
        px = x0 + (x1 - x0) * t
        py = y0 + (y1 - y0) * t
        ix0, ix1 = max(0, int(px - r - 1)), min(W, int(px + r + 2))
        iy0, iy1 = max(0, int(py - r - 1)), min(H, int(py + r + 2))
        for yy in range(iy0, iy1):
            for xx in range(ix0, ix1):
                if (xx - px) ** 2 + (yy - py) ** 2 <= r * r:
                    canvas[yy, xx] = max(canvas[yy, xx], val)


def draw_pixel_arc(canvas: np.ndarray, cx: float, cy: float, rx: float, ry: float, deg0: float, deg1: float, val: float, thickness: float = 1.2):
    steps = 36
    for i in range(steps):
        a0 = math.radians(deg0 + (deg1 - deg0) * (i / float(steps)))
        a1 = math.radians(deg0 + (deg1 - deg0) * ((i + 1) / float(steps)))
        draw_pixel_line(
            canvas,
            cx + math.cos(a0) * rx, cy + math.sin(a0) * ry,
            cx + math.cos(a1) * rx, cy + math.sin(a1) * ry,
            val, thickness,
        )


def draw_pixel_disc(canvas: np.ndarray, cx: float, cy: float, r: float, val: float):
    H, W = canvas.shape
    ix0, ix1 = max(0, int(cx - r - 1)), min(W, int(cx + r + 2))
    iy0, iy1 = max(0, int(cy - r - 1)), min(H, int(cy + r + 2))
    for yy in range(iy0, iy1):
        for xx in range(ix0, ix1):
            d = math.hypot(xx - cx, yy - cy)
            if d <= r:
                canvas[yy, xx] = max(canvas[yy, xx], val * (1.0 - 0.25 * (d / max(0.5, r)) ** 2))


def stamp_keystone_emblem(kind: str, emissive: np.ndarray, trim_mask: np.ndarray, dark_niche: np.ndarray, height: np.ndarray, cx: float, cy: float):
    """在拱心石深黑凹槽中雕刻与命运星图 1:1 呼应的锐利 32-bit 发光图腾！"""
    e = emissive
    t = trim_mask
    if kind == "combat":
        for sgn in (-1, 1):
            draw_pixel_line(e, cx - sgn * 5.2, cy + 5.2, cx + sgn * 5.2, cy - 5.2, 0.96, 1.4)
            draw_pixel_line(e, cx - sgn * 4.2, cy + 1.6, cx - sgn * 1.4, cy + 4.4, 0.92, 1.3)
    elif kind == "bloodtide":
        # 真正的锋利镰刀弯月（差集画法！）+ 三滴鲜红血滴！
        H, W = e.shape
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        outer_m = np.hypot(xx - (cx - 0.5), yy - (cy - 1.2)) <= 5.4
        cut_m = np.hypot(xx - (cx + 2.4), yy - (cy - 2.4)) <= 4.6
        crescent = outer_m & (~cut_m)
        e[crescent] = np.maximum(e[crescent], 0.98)
        draw_pixel_disc(e, cx - 2.6, cy + 4.8, 1.1, 0.92)
        draw_pixel_disc(e, cx + 0.6, cy + 6.0, 1.3, 1.0)
        draw_pixel_disc(e, cx + 3.6, cy + 4.4, 1.0, 0.88)
    elif kind == "event":
        draw_pixel_arc(e, cx, cy - 2.5, 3.6, 3.1, 195, 395, 0.98, 1.6)
        draw_pixel_line(e, cx + 3.0, cy - 0.8, cx, cy + 2.5, 0.96, 1.5)
        draw_pixel_disc(e, cx, cy + 5.6, 1.4, 1.0)
    elif kind == "campfire":
        draw_pixel_line(e, cx - 5.0, cy + 5.4, cx + 5.0, cy + 3.0, 0.72, 1.3)
        draw_pixel_line(e, cx - 5.0, cy + 3.0, cx + 5.0, cy + 5.4, 0.72, 1.3)
        draw_pixel_disc(e, cx, cy + 1.0, 3.6, 0.92)
        draw_pixel_line(e, cx - 2.4, cy + 2.4, cx, cy - 5.8, 1.0, 2.0)
        draw_pixel_line(e, cx + 2.4, cy + 2.4, cx, cy - 5.8, 1.0, 2.0)
        draw_pixel_line(e, cx - 3.6, cy + 1.8, cx - 4.2, cy - 2.2, 0.86, 1.3)
        draw_pixel_line(e, cx + 3.6, cy + 1.8, cx + 4.2, cy - 2.2, 0.86, 1.3)
    elif kind == "shop":
        draw_pixel_line(e, cx, cy - 5.8, cx + 5.2, cy, 0.96, 1.5)
        draw_pixel_line(e, cx + 5.2, cy, cx, cy + 5.8, 0.96, 1.5)
        draw_pixel_line(e, cx, cy + 5.8, cx - 5.2, cy, 0.96, 1.5)
        draw_pixel_line(e, cx - 5.2, cy, cx, cy - 5.8, 0.96, 1.5)
        draw_pixel_line(e, cx, cy - 3.4, cx, cy + 3.4, 1.0, 1.4)
    elif kind == "treasure":
        draw_pixel_line(e, cx - 5.8, cy + 4.4, cx + 5.8, cy + 4.4, 0.94, 1.6)
        draw_pixel_line(e, cx - 5.8, cy + 4.4, cx - 6.2, cy - 2.8, 0.94, 1.5)
        draw_pixel_line(e, cx + 5.8, cy + 4.4, cx + 6.2, cy - 2.8, 0.94, 1.5)
        draw_pixel_line(e, cx - 6.2, cy - 2.8, cx - 2.4, cy + 0.6, 0.96, 1.4)
        draw_pixel_line(e, cx - 2.4, cy + 0.6, cx, cy - 5.4, 1.0, 1.6)
        draw_pixel_line(e, cx, cy - 5.4, cx + 2.4, cy + 0.6, 0.96, 1.4)
        draw_pixel_line(e, cx + 2.4, cy + 0.6, cx + 6.2, cy - 2.8, 0.96, 1.4)
        draw_pixel_disc(e, cx, cy + 1.6, 1.6, 1.0)
    elif kind == "oracle":
        # 全视圣瞳 + 圣十字日轮（嵌在深幽金蓝凹槽内，神圣感核爆！）
        draw_pixel_line(e, cx, cy - 9.5, cx, cy + 9.5, 0.88, 1.4)
        draw_pixel_line(e, cx - 10.5, cy, cx + 10.5, cy, 0.88, 1.4)
        draw_pixel_arc(e, cx, cy + 3.5, 8.2, 5.8, 205, 335, 1.0, 1.6)
        draw_pixel_arc(e, cx, cy - 3.5, 8.2, 5.8, 25, 155, 1.0, 1.6)
        draw_pixel_disc(e, cx, cy, 2.7, 1.0)
    elif kind == "elite":
        # 霸气血红双角恶鬼石雕头颅 + 深黑眼眶灼烧红眼！
        for sgn in (-1, 1):
            draw_pixel_line(t, cx + sgn * 4.5, cy - 2.5, cx + sgn * 11.5, cy - 7.5, 1.0, 2.8)
            draw_pixel_line(t, cx + sgn * 11.5, cy - 7.5, cx + sgn * 13.5, cy - 14.5, 1.0, 2.2)
            draw_pixel_line(e, cx + sgn * 6.5, cy - 4.5, cx + sgn * 12.2, cy - 12.0, 0.88, 1.2)
        # 颅骨外框高浮雕，眼眶处挖深黑底再点灼红怒目！
        draw_pixel_disc(dark_niche, cx, cy + 1.0, 6.2, 1.0)
        draw_pixel_arc(t, cx, cy + 0.5, 6.8, 6.5, 0, 360, 1.0, 1.6)
        for sgn in (-1, 1):
            draw_pixel_line(e, cx + sgn * 1.6, cy + 1.4, cx + sgn * 4.6, cy - 0.6, 1.0, 2.0)
        for ox in (-2.0, 0.0, 2.0):
            draw_pixel_line(e, cx + ox, cy + 3.8, cx + ox, cy + 6.4, 0.82, 1.1)
    elif kind == "boss":
        # 万魔殿·熔炉屠夫巨角铁冠巨首（雄踞双塔之巅，怒目炙火！）
        for sgn in (-1, 1):
            draw_pixel_line(t, cx + sgn * 7.5, cy - 2.0, cx + sgn * 18.0, cy - 7.0, 1.0, 4.0)
            draw_pixel_line(t, cx + sgn * 18.0, cy - 7.0, cx + sgn * 24.5, cy - 16.0, 1.0, 3.2)
            draw_pixel_line(t, cx + sgn * 24.5, cy - 16.0, cx + sgn * 20.0, cy - 21.0, 1.0, 2.0)
            draw_pixel_line(e, cx + sgn * 10.0, cy - 4.2, cx + sgn * 22.0, cy - 15.0, 0.92, 1.3)
        # 顶部三尖哥特铁王冠
        draw_pixel_line(t, cx - 8.5, cy - 4.5, cx - 6.5, cy - 14.5, 1.0, 2.3)
        draw_pixel_line(t, cx - 6.5, cy - 14.5, cx - 2.6, cy - 7.5, 1.0, 2.0)
        draw_pixel_line(t, cx - 2.6, cy - 7.5, cx, cy - 18.5, 1.0, 2.6)
        draw_pixel_line(t, cx, cy - 18.5, cx + 2.6, cy - 7.5, 1.0, 2.0)
        draw_pixel_line(t, cx + 2.6, cy - 7.5, cx + 6.5, cy - 14.5, 1.0, 2.3)
        draw_pixel_line(t, cx + 6.5, cy - 14.5, cx + 8.5, cy - 4.5, 1.0, 2.3)
        # 深暗熔炉面甲 + 炙热熔火双瞳与纵铁栅口
        draw_pixel_disc(dark_niche, cx, cy + 2.5, 8.6, 1.0)
        draw_pixel_arc(t, cx, cy + 2.5, 9.2, 9.0, 0, 360, 1.0, 2.0)
        for sgn in (-1, 1):
            draw_pixel_line(e, cx + sgn * 2.0, cy + 2.0, cx + sgn * 6.8, cy - 1.0, 1.0, 2.3)
        for ox in (-3.2, 0.0, 3.2):
            draw_pixel_line(e, cx + ox, cy + 5.2, cx + ox, cy + 10.2, 0.96, 1.4)

    height[:, :] = np.maximum(height, t * 0.94 + e * 0.22)


def build_single_gate(kind: str, cfg: dict):
    W, H = cfg["size"]
    tier = cfg["tier"]
    seed = cfg["seed"]
    stone_ramp = [hex2rgb(c) for c in cfg["stone"]]
    trim_ramp = [hex2rgb(c) for c in cfg["trim"]]
    glow_lo = hex2rgb(cfg["glow_lo"])
    glow_mid = hex2rgb(cfg["glow_mid"])
    glow_hi = hex2rgb(cfg["glow_hi"])

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx = (W - 1) * 0.5
    dx = np.abs(xx - cx)
    base_y = H - 2.0

    # 1. 纯正哥特双心尖拱（Pointed Ogive Arch）几何参数——底部饱满、顶部汇成挺拔尖锋！
    if tier == "lancet":
        inner_half_w, pillar_w = 20.5, 11.5
        arch_spring_y, arch_apex_y = 54.0, 31.0
        gable_apex_y, crest_y = 6.0, 21.0
    elif tier == "sanctuary":
        inner_half_w, pillar_w = 21.5, 12.5
        arch_spring_y, arch_apex_y = 55.0, 32.0
        gable_apex_y, crest_y = 6.0, 21.5
    elif tier == "oracle":
        inner_half_w, pillar_w = 22.5, 13.0
        arch_spring_y, arch_apex_y = 58.0, 33.0
        gable_apex_y, crest_y = 6.0, 21.0
    elif tier == "elite":
        inner_half_w, pillar_w = 23.0, 14.5
        arch_spring_y, arch_apex_y = 58.0, 33.0
        gable_apex_y, crest_y = 8.0, 22.5
    else:  # boss
        inner_half_w, pillar_w = 26.5, 18.5
        arch_spring_y, arch_apex_y = 64.0, 37.0
        gable_apex_y, crest_y = 14.0, 25.5

    outer_half_w = inner_half_w + pillar_w

    # 真正的双心尖拱方程：圆心位于反向侧，拱顶交汇成清晰锋利的哥特尖角（零馒头圆顶感！）
    arch_h = max(1.0, arch_spring_y - arch_apex_y)
    # 设偏移圆心距中轴 off = 0.45 * inner_half_w，半径 R 满足经过 (inner_half_w, arch_spring_y) 与 (0, arch_apex_y)
    # 用椭圆双心尖拱精确映射：dx_max(y) = (inner_half_w + off) * sqrt(1 - ((spring-y)/R_y)^2) - off
    off = inner_half_w * 0.58
    rad_x = inner_half_w + off
    # 求 R_y 使在 y = arch_apex_y 处 dx_max == 0 => sqrt(1 - (arch_h/R_y)^2) = off / rad_x
    sin_top = math.sqrt(max(0.05, 1.0 - (off / rad_x) ** 2))
    rad_y = arch_h / sin_top
    dy_arch = np.clip(arch_spring_y - yy, 0.0, arch_h)
    inner_arch_w = np.where(
        yy <= arch_spring_y,
        np.maximum(0.0, rad_x * np.sqrt(np.maximum(0.0, 1.0 - (dy_arch / rad_y) ** 2)) - off),
        inner_half_w,
    )
    portal_mask = (yy >= arch_apex_y) & (yy <= base_y) & (dx <= inner_arch_w)

    # 2. 挺拔哥特教堂外轮廓（陡峭人字尖山墙 + 顶心十字/尖棘收峰 + 侧翼阶梯扶壁与小尖塔！）
    gable_t = np.clip((arch_spring_y - yy) / max(1.0, arch_spring_y - gable_apex_y), 0.0, 1.0)
    # 陡峭微凹的哥特飞檐山墙曲线，顶端收拢到 1.5px 锐利顶峰（彻底告别平头切顶！）
    pointed_gable_w = outer_half_w * np.power(np.maximum(0.0, 1.0 - gable_t), 0.88) + 1.4

    if tier == "boss":
        # 万魔殿双翼阶梯哥特黑塔 + 尖锐双铁塔尖 + 飞扶壁外扩基座！
        main_gable = (yy >= gable_apex_y) & (yy <= base_y) & (dx <= outer_half_w * (1.0 - 0.55 * np.power(gable_t, 1.1)))
        # 阶梯逐层内收的双翼重塔
        wing_low = (dx >= outer_half_w - 5.0) & (dx <= outer_half_w + 13.0) & (yy >= 68.0) & (yy <= base_y)
        wing_mid = (dx >= outer_half_w - 5.0) & (dx <= outer_half_w + 10.0) & (yy >= 34.0) & (yy <= 69.0)
        wing_cap = (dx >= outer_half_w - 6.5) & (dx <= outer_half_w + 11.5) & (yy >= 30.0) & (yy <= 35.0)
        tower_cx = outer_half_w + 2.5
        tower_spire = (np.abs(dx - tower_cx) <= np.clip((yy - 11.0) * 0.34, 0.0, 6.5)) & (yy >= 11.0) & (yy <= 31.0)
        body_mask = main_gable | wing_low | wing_mid | wing_cap | tower_spire
    elif tier == "oracle":
        # 苍白神谕圣堂：高挑典雅哥特圣山墙 + 破损顶十字圣环 + 两侧修长飞柱与阶梯石座！
        main_gable = (yy >= gable_apex_y) & (yy <= base_y) & (dx <= pointed_gable_w)
        capital = (dx <= outer_half_w + 4.5) & (yy >= arch_spring_y - 4.0) & (yy <= arch_spring_y + 1.0)
        plinth = (dx <= outer_half_w + 5.0) & (yy >= base_y - 8.0) & (yy <= base_y)
        side_spire = (np.abs(dx - (outer_half_w + 1.0)) <= np.clip((yy - 32.0) * 0.22, 0.0, 3.6)) & (yy >= 32.0) & (yy <= arch_spring_y - 3.0)
        halo_ring = np.abs(np.hypot(xx - cx, yy - crest_y) - 11.5) <= 2.3
        body_mask = main_gable | capital | plinth | side_spire | halo_ring
    elif tier == "elite":
        # 血红精英巨门：锋锐哥特山墙 + 双侧外扩重型飞扶壁 + 两侧高耸血石尖塔！
        main_gable = (yy >= gable_apex_y) & (yy <= base_y) & (dx <= pointed_gable_w)
        buttress = (dx <= outer_half_w + 6.5 * np.clip((yy - 44.0) / 58.0, 0.0, 1.0)) & (yy >= 44.0) & (yy <= base_y)
        side_spire = (np.abs(dx - (outer_half_w - 0.5)) <= np.clip((yy - 15.0) * 0.24, 0.0, 4.8)) & (yy >= 15.0) & (yy <= 45.0)
        body_mask = main_gable | buttress | side_spire
    elif tier == "sanctuary":
        # 庇护/赏赐圣门（篝火/黑市/宝箱）：华丽人字尖山墙 + 顶心哥特三叶尖顶 + 外挑雕花石肩！
        main_gable = (yy >= gable_apex_y) & (yy <= base_y) & (dx <= pointed_gable_w)
        finial = (dx <= 1.8) & (yy >= 2.0) & (yy <= gable_apex_y + 3.0)
        finial_bar = (dx <= 4.5) & (yy >= 4.0) & (yy <= 6.2)
        eaves = (dx <= outer_half_w + 5.5) & (yy >= 41.0) & (yy <= 46.0)
        plinth = (dx <= outer_half_w + 4.5) & (yy >= base_y - 8.0) & (yy <= base_y)
        body_mask = main_gable | finial | finial_bar | eaves | plinth
    else:
        # 标准哥特尖拱门：陡峭教堂人字山墙 + 顶心纤锐十字尖塔 + 左右护卫小尖柱！
        main_gable = (yy >= gable_apex_y) & (yy <= base_y) & (dx <= pointed_gable_w)
        finial = (dx <= 1.6) & (yy >= 2.0) & (yy <= gable_apex_y + 3.0)
        finial_bar = (dx <= 4.0) & (yy >= 4.0) & (yy <= 5.8)
        pinnacle = (np.abs(dx - (outer_half_w - 1.5)) <= np.clip((yy - 20.0) * 0.20, 0.0, 3.8)) & (yy >= 20.0) & (yy <= 46.0)
        plinth = (dx <= outer_half_w + 3.5) & (yy >= base_y - 7.5) & (yy <= base_y)
        body_mask = main_gable | finial | finial_bar | pinnacle | plinth

    medallion_r = 10.5 if tier == "boss" else (8.8 if tier in ("oracle", "elite") else 7.6)
    medallion_d = np.hypot(xx - cx, yy - crest_y)
    medallion = medallion_d <= medallion_r
    body_mask = (body_mask | medallion) & (~portal_mask)

    n_macro = make_noise(H, W, 5.2, seed + 1)
    n_grain = make_noise(H, W, 1.5, seed + 2)
    n_crack = make_noise(H, W, 2.4, seed + 3)
    bayer = np.tile(BAYER4, (H // 4 + 1, W // 4 + 1))[:H, :W]

    # 3. 3D 高度场：圆柱体块 + 双道立体哥特尖拱棱券 + 错缝砌石倒角 + 深黑拱心凹槽！
    height = np.zeros((H, W), dtype=np.float32)
    trim_mask = np.zeros((H, W), dtype=np.float32)
    emissive = np.zeros((H, W), dtype=np.float32)
    dark_niche = np.zeros((H, W), dtype=np.float32)

    pillar_center = inner_half_w + pillar_w * 0.52
    pillar_curve = np.clip(1.0 - ((dx - pillar_center) / max(1.0, pillar_w * 0.72)) ** 2, 0.0, 1.0)
    height = np.where(body_mask, 0.42 + pillar_curve * 0.30 + (n_macro - 0.5) * 0.14 + (n_grain - 0.5) * 0.08, 0.0)

    # 双层哥特尖拱石雕棱肋（Archivolts）
    arch_dist = np.abs(dx - inner_arch_w)
    arch_rib1 = body_mask & (yy >= arch_apex_y - 3.5) & (arch_dist <= 3.5)
    arch_rib2 = body_mask & (yy >= arch_apex_y - 6.5) & (arch_dist >= 4.2) & (arch_dist <= 6.2)
    height = np.where(arch_rib1, np.maximum(height, 0.78), height)
    height = np.where(arch_rib2, np.maximum(height, 0.68), height)
    if kind in ("treasure", "oracle", "elite", "boss", "bloodtide"):
        trim_mask = np.where(arch_rib1 & (arch_dist <= 2.1), 0.92, trim_mask)

    # 错缝精雕石砖与迎光倒角
    course_h = 9.0 if tier == "boss" else 8.0
    course_idx = np.floor(yy / course_h)
    y_in_course = yy % course_h
    h_mortar = (y_in_course < 1.1) & body_mask & (~arch_rib1) & (~medallion)
    brick_w = 14.0
    v_mortar = (((xx + (course_idx % 2) * (brick_w * 0.5)) % brick_w) < 1.0) & body_mask & (~arch_rib1) & (~medallion)
    mortar = h_mortar | v_mortar
    brick_id = np.sin(course_idx * 17.3 + np.floor((xx + (course_idx % 2) * 7.0) / brick_w) * 31.7) * 0.075
    height = np.where(body_mask, height + brick_id, height)
    brick_bevel_top = (y_in_course >= 1.1) & (y_in_course < 2.3) & body_mask & (~arch_rib1) & (~medallion)
    height = np.where(brick_bevel_top, height + 0.14, height)
    height = np.where(mortar, height * 0.34, height)

    # 拱心石内部深黑凹槽（衬托 9 枚星图发光图腾，对比度直接翻倍！）+ 金属外圈边框
    niche_in = medallion_d <= (medallion_r - 1.9)
    dark_niche = np.where(niche_in, 1.0, dark_niche)
    height = np.where(niche_in, 0.22, height)
    trim_mask = np.where(medallion & (medallion_d >= medallion_r - 2.0), 0.96, trim_mask)

    base_cap = body_mask & (yy >= base_y - 8.5) & (yy <= base_y - 6.5)
    height = np.where(base_cap, np.maximum(height, 0.82), height)

    # 4. 房型专属特色建筑雕塑
    if kind == "campfire":
        for sgn in (-1, 1):
            bx = cx + sgn * (outer_half_w + 0.5)
            by = 40.0
            draw_pixel_line(trim_mask, bx - 4.5, by, bx + 4.5, by, 1.0, 2.5)
            draw_pixel_line(trim_mask, bx - 3.5, by + 2.0, bx + 3.5, by + 2.0, 1.0, 2.0)
            body_mask = body_mask | (trim_mask > 0.2)
            draw_pixel_disc(emissive, bx, by - 3.5, 4.0, 0.96)
            draw_pixel_line(emissive, bx - 2.4, by - 2.5, bx, by - 10.5, 1.0, 2.4)
            draw_pixel_line(emissive, bx + 2.4, by - 2.5, bx, by - 10.5, 1.0, 2.4)
            draw_pixel_disc(emissive, bx, by - 2.5, 2.2, 1.0)
    elif kind == "shop":
        for sgn in (-1, 1):
            lx = cx + sgn * (outer_half_w + 3.0)
            ly = 53.0
            draw_pixel_line(trim_mask, cx + sgn * (outer_half_w - 3.0), 43.0, lx, 43.0, 1.0, 2.0)
            draw_pixel_line(trim_mask, lx, 43.0, lx, ly - 4.5, 1.0, 1.4)
            draw_pixel_line(trim_mask, lx - 3.2, ly - 4.5, lx + 3.2, ly - 4.5, 1.0, 1.6)
            draw_pixel_line(trim_mask, lx - 3.2, ly + 4.5, lx + 3.2, ly + 4.5, 1.0, 1.6)
            body_mask = body_mask | (trim_mask > 0.2)
            draw_pixel_disc(emissive, lx, ly, 3.0, 1.0)
    elif kind == "treasure":
        for sgn in (-1, 1):
            px = cx + sgn * (inner_half_w + pillar_w * 0.5)
            draw_pixel_line(trim_mask, px, 46.0, px, base_y - 9.0, 1.0, 3.4)
            draw_pixel_disc(emissive, px, 58.0, 2.4, 0.96)
            draw_pixel_disc(emissive, px, 76.0, 2.0, 0.88)
    elif kind == "oracle":
        flute = body_mask & (yy >= arch_spring_y) & (yy <= base_y - 8.0) & (((dx - inner_half_w) % 3.5) < 1.0)
        height = np.where(flute, height - 0.14, height)
        # 优雅细腻的金缮裂纹
        gold_vein = body_mask & (~niche_in) & (np.abs(n_crack - 0.50) < 0.020) & (yy >= 34.0) & (yy <= base_y - 6.0)
        emissive = np.where(gold_vein, np.maximum(emissive, 0.86), emissive)
        trim_mask = np.where(gold_vein, np.maximum(trim_mask, 0.85), trim_mask)
        for sgn in (-1, 1):
            draw_pixel_disc(emissive, cx + sgn * (inner_half_w + 6.5), 60.0, 2.2, 0.96)
    elif kind == "elite":
        for sgn in (-1, 1):
            px = cx + sgn * (inner_half_w + pillar_w * 0.52)
            for k in range(5):
                y_a = 46.0 + k * 10.5
                draw_pixel_line(trim_mask, px - sgn * 5.5, y_a, px + sgn * 6.0, y_a + 6.5, 1.0, 2.2)
                draw_pixel_line(trim_mask, px + sgn * 4.5, y_a + 3.0, px + sgn * 8.8, y_a + 0.8, 1.0, 1.5)
            draw_pixel_disc(emissive, cx + sgn * (outer_half_w - 0.5), 40.0, 3.0, 0.98)
            draw_pixel_line(emissive, cx + sgn * (outer_half_w - 0.5), 39.0, cx + sgn * (outer_half_w - 0.5), 31.0, 0.96, 1.8)
        blood_crack = body_mask & (~niche_in) & (np.abs(n_crack - 0.48) < 0.017) & (yy >= 40.0)
        emissive = np.where(blood_crack, np.maximum(emissive, 0.78), emissive)
    elif kind == "boss":
        # 更纤细锐利、宛如撕裂黑曜岩的炽热熔岩裂脉（告别杂乱厚网！）
        magma_crack = body_mask & (~niche_in) & (np.abs(n_crack - 0.50) < 0.019) & (yy >= 34.0) & (yy <= base_y - 4.0)
        emissive = np.where(magma_crack, np.maximum(emissive, 0.94), emissive)
        for sgn in (-1, 1):
            tx = cx + sgn * (outer_half_w + 2.5)
            draw_pixel_disc(emissive, tx, 27.0, 3.6, 0.98)
            draw_pixel_line(emissive, tx - 2.2, 27.0, tx, 17.0, 1.0, 2.2)
            draw_pixel_line(emissive, tx + 2.2, 27.0, tx, 17.0, 1.0, 2.2)
            for band_y in (50.0, 72.0, 92.0):
                draw_pixel_line(trim_mask, tx - 7.5, band_y, tx + 7.5, band_y, 1.0, 2.6)
    else:
        for sgn in (-1, 1):
            lx = cx + sgn * (inner_half_w + pillar_w * 0.54)
            ly = 62.0
            draw_pixel_line(trim_mask, lx - 2.5, ly - 4.0, lx + 2.5, ly - 4.0, 1.0, 1.5)
            draw_pixel_line(trim_mask, lx - 2.5, ly + 4.0, lx + 2.5, ly + 4.0, 1.0, 1.5)
            draw_pixel_disc(emissive, lx, ly, 2.3, 0.96)

    # 5. 在深槽内雕刻 1:1 呼应星图的发光图腾！
    stamp_keystone_emblem(kind, emissive, trim_mask, dark_niche, height, cx, crest_y)
    solid_mask = (body_mask | (trim_mask > 0.25)) & (~portal_mask)

    # 6. 32-bit 定向光照 + 4x4 Bayer 有序抖动着石色
    gy, gx = np.gradient(gaussian_filter(height, sigma=0.7))
    shade = 0.46 + height * 0.36 - gx * 0.55 - gy * 0.72
    shade *= 0.85 + 0.22 * (1.0 - yy / float(H))
    inner_rim = np.exp(-np.maximum(0.0, dx - inner_arch_w) / 4.2) * (yy >= arch_apex_y - 2.0) * 0.14
    shade = np.clip(shade + inner_rim, 0.0, 1.0)

    rgb = np.zeros((H, W, 3), dtype=np.uint8)
    alpha = np.where(solid_mask, 255, 0).astype(np.uint8)

    s_idx = np.clip(np.round(shade * 7.0 + bayer * 0.65).astype(np.int32), 0, 7)
    t_idx = np.clip(np.round(shade * 4.0 + bayer * 0.55).astype(np.int32), 0, 4)

    for i in range(8):
        m = solid_mask & (trim_mask <= 0.35) & (s_idx == i)
        rgb[m] = stone_ramp[i]
    for i in range(5):
        m = solid_mask & (trim_mask > 0.35) & (t_idx == i)
        rgb[m] = trim_ramp[i]

    # 拱心石深黑凹槽强压暗底（把发光浮雕衬得像宝石一般清脆！）
    niche_mask = solid_mask & (dark_niche > 0.5) & (trim_mask <= 0.35)
    rgb[niche_mask] = (rgb[niche_mask].astype(np.float32) * 0.28 + np.array(stone_ramp[0], dtype=np.float32) * 0.72).astype(np.uint8)

    # 1px 清晰深色像素收边轮廓
    padded = np.pad(solid_mask, 1, mode="constant", constant_values=False)
    is_outline = solid_mask & ~(
        padded[:-2, 1:-1] & padded[2:, 1:-1] & padded[1:-1, :-2] & padded[1:-1, 2:]
    )
    rgb[is_outline] = stone_ramp[0]

    em_slot = solid_mask & (emissive > 0.35)
    rgb[em_slot] = (
        rgb[em_slot].astype(np.float32) * 0.52
        + np.array(glow_lo, dtype=np.float32) * 0.48
    ).astype(np.uint8)

    rgba = np.dstack([rgb, alpha])
    gate_img = Image.fromarray(rgba, mode="RGBA")
    gate_img.save(OUT_DIR / f"gate_{kind}.png")

    norm_rgb = compute_normal_map(height, alpha, strength=3.4)
    Image.fromarray(norm_rgb, mode="RGB").save(OUT_DIR / f"gate_{kind}_normal.png")

    # 发光符文层（严格保留核心锐度 + 适度外晕）
    em_halo = gaussian_filter(emissive, sigma=1.35) * 0.46
    em_sig = np.clip(np.maximum(emissive, em_halo), 0.0, 1.0)
    em_rgba = np.zeros((H, W, 4), dtype=np.uint8)
    lo_c = np.array(glow_lo, dtype=np.float32)
    mid_c = np.array(glow_mid, dtype=np.float32)
    hi_c = np.array(glow_hi, dtype=np.float32)
    t1 = np.clip(em_sig * 2.0, 0.0, 1.0)[:, :, None]
    t2 = np.clip((em_sig - 0.58) / 0.42, 0.0, 1.0)[:, :, None]
    em_col = lo_c * (1.0 - t1) + mid_c * t1
    em_col = em_col * (1.0 - t2) + hi_c * t2
    em_rgba[:, :, :3] = np.clip(em_col, 0, 255).astype(np.uint8)
    em_rgba[:, :, 3] = np.clip(np.power(em_sig, 0.88) * 255.0, 0, 255).astype(np.uint8)
    em_img = Image.fromarray(em_rgba, mode="RGBA")
    em_img.save(OUT_DIR / f"gate_{kind}_emissive.png")

    pm_u8 = np.where(portal_mask, 255, 0).astype(np.uint8)
    Image.fromarray(pm_u8, mode="L").save(OUT_DIR / f"gate_{kind}_portal_mask.png")

    # 保存 5: 3 帧活体手绘简笔画「门扉幻象」精灵表 (3*W x H RGBA，严格裁切于尖拱门洞内！)
    app_strip, app_f1 = build_portal_apparition_3f(
        kind, cfg, W, H, cx, inner_half_w, arch_apex_y, base_y, portal_mask
    )
    app_strip.save(OUT_DIR / f"gate_{kind}_apparition_3f.png")

    print(f"Built 32-bit v2 gate_{kind} ({W}x{H}, tier={tier}) + 3f apparition")
    return gate_img, em_img, pm_u8, app_f1, app_strip


# ═══════════════════════════════════════════════════════════════════════════
# 门扉手绘简笔画幻象引擎（3 帧沸腾手绘微动画 · 100 分点睛灵魂！）
# ═══════════════════════════════════════════════════════════════════════════
class ArchSketchCanvas:
    """在尖拱门洞归一化坐标 (u in [0..1], v in [0..1]) 内绘出实色上色 + 黑墨收边的 32-bit 1× 像素门扉幻象。"""

    def __init__(self, W: int, H: int, cx: float, inner_half_w: float, apex_y: float, base_y: float, seed: int):
        self.W = W
        self.H = H
        self.cx = cx
        self.half_w = inner_half_w
        self.apex_y = apex_y
        self.arch_h = max(1.0, base_y - apex_y)
        self.rng = np.random.default_rng(seed)
        self.line = np.zeros((H, W), dtype=np.float32)       # 主黑墨轮廓线条 / 纯黑剪影
        self.flame = np.zeros((H, W), dtype=np.float32)      # 燃烧火焰 / 圣洁外晕层
        self.hot = np.zeros((H, W), dtype=np.float32)        # 眼瞳 / 齿锋 / 烛火 / 星芒炽白高光芯
        self.paint_rgb = np.zeros((H, W, 3), dtype=np.float32)  # 32-bit 实体上色底盘（压住背景杂波，清晰立体！）
        self.paint_a = np.zeros((H, W), dtype=np.float32)
        self.fg_rgb = np.zeros((H, W, 3), dtype=np.float32)     # 叠在墨线之上的局部亮彩点睛（宝石/瞳色/泪光）
        self.fg_a = np.zeros((H, W), dtype=np.float32)

    def _layer(self, name: str) -> np.ndarray:
        return self.line if name == "line" else (self.flame if name == "flame" else self.hot)

    def _to_px(self, u: float, v: float):
        x = self.cx + (u - 0.5) * (self.half_w * 2.0)
        y = self.apex_y + v * self.arch_h
        return x, y

    @staticmethod
    def _parse_rgb(col) -> np.ndarray:
        if isinstance(col, str):
            return np.array(hex2rgb(col), dtype=np.float32)
        return np.array(col, dtype=np.float32)

    def _apply_paint_mask(self, mask: np.ndarray, col, alpha: float = 1.0, fg: bool = False):
        rgb = self._parse_rgb(col)
        dst_rgb = self.fg_rgb if fg else self.paint_rgb
        dst_a = self.fg_a if fg else self.paint_a
        m = mask.astype(np.float32) * float(alpha)
        if not np.any(m > 0.0):
            return
        new_a = np.clip(m + dst_a * (1.0 - m), 0.0, 1.0)
        safe = np.maximum(new_a, 1e-5)
        dst_rgb[:, :, :] = (
            rgb[None, None, :] * m[:, :, None]
            + dst_rgb * dst_a[:, :, None] * (1.0 - m[:, :, None])
        ) / safe[:, :, None]
        dst_a[:, :] = new_a

    def paint_poly(self, pts, col, alpha: float = 1.0, fg: bool = False):
        mask = self._raster_poly_mask(pts)
        self._apply_paint_mask(mask, col, alpha=alpha, fg=fg)

    def paint_ellipse(self, cu: float, cv: float, ru: float, rv: float, col, alpha: float = 1.0, fg: bool = False):
        mask = self._raster_ellipse_mask(cu, cv, ru, rv)
        self._apply_paint_mask(mask, col, alpha=alpha, fg=fg)

    def paint_dot(self, u: float, v: float, r_px: float, col, alpha: float = 1.0, fg: bool = False):
        tmp = np.zeros((self.H, self.W), dtype=np.float32)
        px, py = self._to_px(u, v)
        draw_pixel_disc(tmp, px, py, r_px, 1.0)
        self._apply_paint_mask(tmp > 0.15, col, alpha=alpha, fg=fg)

    def paint_line(self, pts, col, thick: float = 2.0, alpha: float = 1.0, fg: bool = False, closed: bool = False):
        tmp = np.zeros((self.H, self.W), dtype=np.float32)
        arr = list(pts)
        if closed and len(arr) >= 2:
            arr.append(arr[0])
        for i in range(len(arr) - 1):
            x0, y0 = self._to_px(*arr[i])
            x1, y1 = self._to_px(*arr[i + 1])
            draw_pixel_line(tmp, x0, y0, x1, y1, 1.0, thick)
        self._apply_paint_mask(tmp > 0.15, col, alpha=alpha, fg=fg)

    def paint_bezier(self, p0, p1, p2, p3, col, thick: float = 2.0, alpha: float = 1.0, fg: bool = False, steps: int = 16):
        pts = self._bezier_pts(p0, p1, p2, p3, steps=steps)
        self.paint_line(pts, col, thick=thick, alpha=alpha, fg=fg)

    def erase_paint_poly(self, pts):
        mask = self._raster_poly_mask(pts)
        self.paint_a[mask] = 0.0

    def erase_paint_ellipse(self, cu: float, cv: float, ru: float, rv: float):
        mask = self._raster_ellipse_mask(cu, cv, ru, rv)
        self.paint_a[mask] = 0.0

    @staticmethod
    def _bezier_pts(p0, p1, p2, p3, steps: int = 16):
        pts = []
        for i in range(steps + 1):
            t = i / float(steps)
            mt = 1.0 - t
            u = (mt ** 3) * p0[0] + 3 * (mt ** 2) * t * p1[0] + 3 * mt * (t ** 2) * p2[0] + (t ** 3) * p3[0]
            v = (mt ** 3) * p0[1] + 3 * (mt ** 2) * t * p1[1] + 3 * mt * (t ** 2) * p2[1] + (t ** 3) * p3[1]
            pts.append((u, v))
        return pts

    def poly(self, pts, layer="line", val: float = 0.95, thick: float = 1.45, wobble: float = 0.35, closed: bool = False):
        target = self._layer(layer)
        arr = list(pts)
        if closed and len(arr) >= 2:
            arr.append(arr[0])
        for i in range(len(arr) - 1):
            x0, y0 = self._to_px(*arr[i])
            x1, y1 = self._to_px(*arr[i + 1])
            jx0 = float(self.rng.uniform(-wobble, wobble))
            jy0 = float(self.rng.uniform(-wobble, wobble))
            jx1 = float(self.rng.uniform(-wobble, wobble))
            jy1 = float(self.rng.uniform(-wobble, wobble))
            draw_pixel_line(target, x0 + jx0, y0 + jy0, x1 + jx1, y1 + jy1, val, thick)

    def bezier(self, p0, p1, p2, p3, layer="line", val: float = 0.98, thick: float = 1.5, wobble: float = 0.16, steps: int = 16):
        pts = self._bezier_pts(p0, p1, p2, p3, steps=steps)
        self.poly(pts, layer=layer, val=val, thick=thick, wobble=wobble, closed=False)

    def arc(self, cu: float, cv: float, ru: float, rv: float, deg0: float, deg1: float, layer="line", val: float = 0.95, thick: float = 1.45, wobble: float = 0.28, steps: int = 18):
        pts = []
        for i in range(steps + 1):
            a = math.radians(deg0 + (deg1 - deg0) * (i / float(steps)))
            pts.append((cu + math.cos(a) * ru, cv + math.sin(a) * rv))
        self.poly(pts, layer=layer, val=val, thick=thick, wobble=wobble, closed=False)

    def dot(self, u: float, v: float, r_px: float, layer="hot", val: float = 1.0):
        target = self._layer(layer)
        px, py = self._to_px(u, v)
        draw_pixel_disc(target, px, py, r_px, val)

    def _raster_poly_mask(self, pts) -> np.ndarray:
        im = Image.new("L", (self.W, self.H), 0)
        dr = ImageDraw.Draw(im)
        px_pts = [self._to_px(u, v) for (u, v) in pts]
        dr.polygon(px_pts, fill=255)
        return np.asarray(im, dtype=np.uint8) > 127

    def fill_poly(self, pts, layer="line", val: float = 1.0):
        target = self._layer(layer)
        mask = self._raster_poly_mask(pts)
        target[mask] = np.maximum(target[mask], val)

    def carve_poly(self, pts, layer="line"):
        target = self._layer(layer)
        mask = self._raster_poly_mask(pts)
        target[mask] = 0.0

    def _raster_ellipse_mask(self, cu: float, cv: float, ru: float, rv: float) -> np.ndarray:
        yy, xx = np.mgrid[0:self.H, 0:self.W].astype(np.float32)
        cx, cy = self._to_px(cu, cv)
        rx = max(0.5, ru * self.half_w * 2.0)
        ry = max(0.5, rv * self.arch_h)
        return (((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2) <= 1.0

    def fill_ellipse(self, cu: float, cv: float, ru: float, rv: float, layer="line", val: float = 1.0):
        target = self._layer(layer)
        mask = self._raster_ellipse_mask(cu, cv, ru, rv)
        target[mask] = np.maximum(target[mask], val)

    def carve_ellipse(self, cu: float, cv: float, ru: float, rv: float, layer="line"):
        target = self._layer(layer)
        mask = self._raster_ellipse_mask(cu, cv, ru, rv)
        target[mask] = 0.0

    def fill_heart(self, cu: float, cv: float, ru: float, rv: float, layer="line", val: float = 1.0):
        """在 1× 像素网格上绘出清晰对称的小桃心实心剪影（专供普通战斗 A 的标志性桃心眼窝！）。"""
        pts = []
        steps = 28
        for i in range(steps):
            t = (2.0 * math.pi * i) / float(steps)
            hx = 16.0 * (math.sin(t) ** 3) / 16.0
            hy = -(13.0 * math.cos(t) - 5.0 * math.cos(2 * t) - 2.0 * math.cos(3 * t) - math.cos(4 * t)) / 15.0
            pts.append((cu + hx * ru, cv + hy * rv))
        self.fill_poly(pts, layer=layer, val=val)

    def render_rgba(self, portal_mask: np.ndarray, glow_lo, glow_mid, glow_hi, warm_core_tint=None) -> Image.Image:
        # ★★ 2026 原生 1× 32-bit 实体上色 + 铁胆黑墨收边渲染（以王最满意的精英门实体剪影质感为标杆，全 9 门清晰立体零违和！）★★
        ink_col = np.array([18.0, 9.0, 11.0], dtype=np.float32)        # 浓黑铁胆墨线
        flame_col = np.array(glow_hi if warm_core_tint is None else warm_core_tint, dtype=np.float32)
        hot_col = np.array([255.0, 250.0, 234.0], dtype=np.float32)    # 纯白炽亮眼眸/獠牙/烛火/圣环高光！

        sig_line = np.clip(self.line, 0.0, 1.0)
        sig_paint = np.clip(self.paint_a, 0.0, 1.0)
        sig_fg = np.clip(self.fg_a, 0.0, 1.0)
        solid_union = np.maximum(sig_line, np.maximum(sig_paint, sig_fg))

        flame_halo = gaussian_filter(self.flame, sigma=1.30) * 0.64
        sig_flame = np.clip(np.maximum(self.flame, flame_halo), 0.0, 1.0)
        sig_hot = np.clip(self.hot, 0.0, 1.0)
        hot_halo = gaussian_filter(sig_hot, sigma=0.90) * 0.42
        # 给整个上色实体/黑墨剪影的外轮廓衬一缕柔亮主题背光晕（同款精英门的高级悬浮发光边缘！）
        rim_halo = gaussian_filter(solid_union, sigma=1.05) * 0.36 * (1.0 - solid_union * 0.78)

        out_rgb = np.zeros((self.H, self.W, 3), dtype=np.float32)
        out_a = np.zeros((self.H, self.W), dtype=np.float32)

        def composite_over(layer_rgb, layer_a):
            nonlocal out_rgb, out_a
            new_a = np.clip(layer_a + out_a * (1.0 - layer_a), 0.0, 1.0)
            safe = np.maximum(new_a, 1e-5)
            out_rgb = (layer_rgb * layer_a[:, :, None] + out_rgb * out_a[:, :, None] * (1.0 - layer_a[:, :, None])) / safe[:, :, None]
            out_a = new_a

        # 1. 柔亮轮廓背光晕 + 火焰/圣光背景层
        composite_over(flame_col[None, None, :], np.clip(rim_halo + sig_flame * 0.88 + hot_halo * 0.45, 0.0, 1.0))
        # 2. 32-bit 实色明暗上色层（压住背后动态雾气，让每一扇门的画都像真精灵般扎实清楚！）
        composite_over(self.paint_rgb, sig_paint)
        # 3. 浓黑铁胆墨线收边 / 精英纯黑剪影
        composite_over(ink_col[None, None, :], sig_line * 0.97)
        # 4. 叠在墨线之上的局部彩绘点睛（蓝宝石圣瞳、血滴、腮红、金饰等）
        composite_over(self.fg_rgb, sig_fg)
        # 5. 眼瞳、獠牙、圣环星芒、烛火、金币等极亮高光点睛！
        composite_over(hot_col[None, None, :], np.clip(sig_hot * 0.99, 0.0, 1.0))

        # 严格裁切在尖拱门洞内并留 1px 石框呼吸缝
        inner_safe = portal_mask.copy()
        pad = np.pad(portal_mask, 1, mode="constant", constant_values=False)
        inner_safe &= (pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:])
        out_a = np.where(inner_safe, out_a, 0.0)

        rgba = np.dstack([np.clip(out_rgb, 0.0, 255.0).astype(np.uint8), np.clip(out_a * 255.0, 0, 255).astype(np.uint8)])
        return Image.fromarray(rgba, mode="RGBA")


def draw_apparition_frame(kind: str, sc: ArchSketchCanvas, f: int):
    """为 9 种房型在 1× 32-bit 像素网格上纯手绘暗黑简笔画门扉幻象（f in {0, 1, 2} 三帧灵动微动画！）。"""
    s1 = (0.0, 1.0, -0.7)[f]
    s2 = (-0.6, 0.5, 1.0)[f]
    bob = (0.0, -0.020, 0.012)[f]

    if kind == "elite":
        # ★★ 照着王选中的 C 纯手绘 1× 像素版：纯黑弧弯大恶魔角 + 跃动火焰黑影 + 抠出炽白斜挑邪眼与锯齿狂笑！★★
        laugh = (0.0, 0.022, 0.010)[f]
        sw1 = s1 * 0.030
        sw2 = s2 * 0.030

        # 1. 背后暗暗翻涌的烈焰外晕（让纯黑恶魔剪影在血红门幕中带着滚烫金红火边！）
        sc.fill_ellipse(0.50, 0.59 + bob, 0.34, 0.24, layer="flame", val=0.56)
        for ox, top_y, sw in [(0.38, 0.30, sw1), (0.50, 0.16, -sw2), (0.62, 0.30, -sw1)]:
            sc.poly([(ox - 0.03, 0.44 + bob), (ox + sw, top_y + bob), (ox + 0.03, 0.44 + bob)], layer="flame", val=0.72, thick=2.2, wobble=0.18)

        # 2. 纯黑火焰恶魔剪影主体（宽圆焰鬃向两侧翻卷 + 尖焰下巴 + 角间纤细 S 形摇曳黑火苗！）
        body_pts = [
            (0.50, 0.88 + bob),                             # 底部火焰尖尾
            (0.41, 0.80 + bob),
            (0.35 + sw2 * 0.4, 0.83 + bob),                 # 左下焰尖
            (0.29, 0.74 + bob),
            (0.18 + sw1 * 0.6, 0.69 + bob),                 # 左下翻卷焰舌
            (0.24, 0.62 + bob),
            (0.14 - sw2 * 0.6, 0.55 + bob),                 # 左中翻卷焰舌
            (0.23, 0.50 + bob),
            (0.18 + sw1 * 0.5, 0.42 + bob),                 # 左上颊焰
            (0.29, 0.45 + bob),
            (0.37, 0.41 + bob),                             # 额心凹谷（把双角彻底留白衬托出来！）
            (0.45, 0.41 + bob),
            (0.50, 0.42 + bob),
            (0.55, 0.41 + bob),
            (0.63, 0.41 + bob),
            (0.71, 0.45 + bob),
            (0.82 - sw1 * 0.5, 0.42 + bob),                 # 右上颊焰
            (0.77, 0.50 + bob),
            (0.86 + sw2 * 0.6, 0.55 + bob),                 # 右中翻卷焰舌
            (0.76, 0.62 + bob),
            (0.82 - sw1 * 0.6, 0.69 + bob),                 # 右下翻卷焰舌
            (0.71, 0.74 + bob),
            (0.65 - sw2 * 0.4, 0.83 + bob),                 # 右下焰尖
            (0.59, 0.80 + bob),
        ]
        sc.fill_poly(body_pts, layer="line", val=1.0)

        # 3. 标志性双弯月大恶魔角（圆润外展再强烈内勾，把火焰怀抱在双角之间，绝不糊成叉子！）
        for sgn in (-1, 1):
            horn_pts = [
                (0.50 + sgn * 0.14, 0.45 + bob),
                (0.50 + sgn * 0.30, 0.41 + bob),
                (0.50 + sgn * 0.39, 0.32 + bob),
                (0.50 + sgn * 0.38, 0.21 + bob),
                (0.50 + sgn * 0.25, 0.14 + bob + s1 * 0.008),  # 强烈内弯尖角！
                (0.50 + sgn * 0.30, 0.22 + bob),
                (0.50 + sgn * 0.28, 0.31 + bob),
                (0.50 + sgn * 0.19, 0.37 + bob),
                (0.50 + sgn * 0.10, 0.40 + bob),
            ]
            sc.fill_poly(horn_pts, layer="line", val=1.0)

        # 双角怀抱中的纤细 S 形跃动黑火苗（与粗壮双角形成优雅疏密对比！）
        sc.bezier(
            (0.49, 0.43 + bob),
            (0.44 + sw1, 0.33 + bob),
            (0.55 - sw2, 0.26 + bob),
            (0.50 + sw1 * 1.1, 0.15 + bob),
            layer="line", val=1.0, thick=2.1, wobble=0.10,
        )
        sc.bezier(
            (0.43, 0.43 + bob),
            (0.39 - sw2 * 0.7, 0.34 + bob),
            (0.43 + sw1 * 0.6, 0.29 + bob),
            (0.41 + sw2 * 0.8, 0.24 + bob),
            layer="line", val=1.0, thick=1.45, wobble=0.08,
        )
        sc.bezier(
            (0.57, 0.43 + bob),
            (0.61 + sw2 * 0.7, 0.34 + bob),
            (0.57 - sw1 * 0.6, 0.29 + bob),
            (0.59 - sw2 * 0.8, 0.24 + bob),
            layer="line", val=1.0, thick=1.45, wobble=0.08,
        )

        # 4. 抠出两只上挑犀利白亮恶魔邪眼（精准对称 V 眉威压！）
        for sgn in (-1, 1):
            eye_pts = [
                (0.50 + sgn * 0.055, 0.555 + bob),
                (0.50 + sgn * 0.235, 0.495 + bob),
                (0.50 + sgn * 0.205, 0.568 + bob),
                (0.50 + sgn * 0.085, 0.575 + bob),
            ]
            sc.carve_poly(eye_pts, layer="line")
            sc.fill_poly(eye_pts, layer="hot", val=1.0)

        # 5. 抠出对称弯月锯齿狂笑大嘴 + 干净锋利的交错黑墨獠牙！
        mouth_poly = [
            (0.28, 0.605 + bob),
            (0.39, 0.642 + bob),
            (0.50, 0.654 + bob),
            (0.61, 0.642 + bob),
            (0.72, 0.605 + bob),
            (0.68, 0.705 + bob + laugh * 0.6),
            (0.59, 0.758 + bob + laugh),
            (0.50, 0.774 + bob + laugh),
            (0.41, 0.758 + bob + laugh),
            (0.32, 0.705 + bob + laugh * 0.6),
        ]
        sc.carve_poly(mouth_poly, layer="line")
        sc.fill_poly(mouth_poly, layer="hot", val=1.0)

        # 对称上牙 4 枚、下牙 3 枚：先干净切掉 hot，再用黑墨压实牙尖，对称犀利如刀！
        for tx, ty_base in [(0.365, 0.624), (0.455, 0.646), (0.545, 0.646), (0.635, 0.624)]:
            t_poly = [
                (tx - 0.022, ty_base - 0.01 + bob),
                (tx + 0.022, ty_base - 0.01 + bob),
                (tx, ty_base + 0.052 + bob + laugh * 0.25),
            ]
            sc.carve_poly(t_poly, layer="hot")
            sc.fill_poly(t_poly, layer="line", val=1.0)
        for bx, by_base in [(0.41, 0.758), (0.50, 0.775), (0.59, 0.758)]:
            b_poly = [
                (bx - 0.022, by_base + 0.008 + bob + laugh),
                (bx + 0.022, by_base + 0.008 + bob + laugh),
                (bx, by_base - 0.052 + bob + laugh * 0.65),
            ]
            sc.carve_poly(b_poly, layer="hot")
            sc.fill_poly(b_poly, layer="line", val=1.0)

    elif kind == "campfire":
        # ★★ 照着王选中的 B 纯手绘 1× 实体上色版：圣洁深海蓝头纱（补色高反差！）+ 暖瓷小圆脸 + 纤细星冠光环 + 象牙滴蜡圣烛！★★
        sway = s2 * 0.010
        glint = (0.70, 1.0, 0.80)[f]

        # 1. 头纱实体上色（古典圣母深靛蓝 #24335c，在暖橙篝火门幕里高雅互补、一眼惊艳！）
        left_veil = sc._bezier_pts((0.50, 0.315), (0.31, 0.325), (0.21, 0.46), (0.16 + sway, 0.75), steps=14)
        right_veil = sc._bezier_pts((0.50, 0.315), (0.69, 0.325), (0.79, 0.46), (0.84 - sway, 0.75), steps=14)
        veil_poly = left_veil + [(0.26, 0.79), (0.74, 0.79)] + list(reversed(right_veil))
        sc.paint_poly(veil_poly, "#25345e")
        # 左侧受光头纱柔亮蓝 + 兜帽内窝深靛影
        sc.paint_poly(left_veil + [(0.34, 0.72), (0.46, 0.38)], "#3b518a", alpha=0.85)
        sc.paint_ellipse(0.50, 0.50, 0.22, 0.16, "#141b36")
        # 柔和暖象牙肩衣
        sc.paint_poly([(0.29, 0.71), (0.71, 0.71), (0.66, 0.84), (0.34, 0.84)], "#e0c7a4")
        sc.paint_poly([(0.29, 0.71), (0.50, 0.71), (0.48, 0.82), (0.34, 0.82)], "#f2dfc2", alpha=0.85)

        # 2. 暖瓷小圆脸（实色柔肤底 + 淡淡蜜桃暖腮红，彻底告别镂空杂乱感！）
        sc.paint_ellipse(0.50, 0.51, 0.182, 0.132, "#f5dec2")
        sc.paint_ellipse(0.50, 0.47, 0.145, 0.085, "#fff0db", alpha=0.75)
        sc.paint_dot(0.375, 0.545, 1.8, "#e69e82", alpha=0.60)
        sc.paint_dot(0.625, 0.545, 1.8, "#e69e82", alpha=0.60)
        # 温柔棕色中分刘海弧
        sc.paint_poly([(0.50, 0.375), (0.36, 0.43), (0.33, 0.50), (0.42, 0.44)], "#472c24")
        sc.paint_poly([(0.50, 0.375), (0.64, 0.43), (0.67, 0.50), (0.58, 0.44)], "#36201a")

        # 3. 头顶纤细星冠半月光环（金白光辉 + 清晰四芒圣星！）
        hy = 0.23 + bob * 0.55
        sc.arc(0.50, hy + 0.115, 0.28, 0.125, 206, 334, layer="flame", val=0.85, thick=1.6, wobble=0.06, steps=20)
        sc.arc(0.50, hy + 0.115, 0.28, 0.125, 210, 330, layer="hot", val=0.95, thick=0.95, wobble=0.04, steps=18)
        star_cy = hy - 0.020
        sc.poly([(0.50, star_cy - 0.072), (0.50, star_cy + 0.072)], layer="hot", val=1.0, thick=1.4, wobble=0.03)
        sc.poly([(0.425, star_cy), (0.575, star_cy)], layer="hot", val=1.0, thick=1.4, wobble=0.03)
        sc.dot(0.50, star_cy, 1.8, layer="hot", val=1.0)
        for gx, gy in [(0.31, hy + 0.015), (0.69, hy + 0.015), (0.21, hy + 0.075), (0.79, hy + 0.075)]:
            sc.dot(gx, gy, 0.95, layer="hot", val=glint)

        # 4. 干净黑墨收边 + 安详弯弯闭眼微笑
        sc.bezier((0.50, 0.315), (0.31, 0.325), (0.21, 0.46), (0.16 + sway, 0.75), layer="line", val=1.0, thick=1.75, wobble=0.08)
        sc.bezier((0.50, 0.315), (0.69, 0.325), (0.79, 0.46), (0.84 - sway, 0.75), layer="line", val=1.0, thick=1.75, wobble=0.08)
        sc.bezier((0.50, 0.375), (0.37, 0.415), (0.31, 0.53), (0.24 + sway * 0.7, 0.74), layer="line", val=0.92, thick=1.25, wobble=0.06)
        sc.bezier((0.50, 0.375), (0.63, 0.415), (0.69, 0.53), (0.76 - sway * 0.7, 0.74), layer="line", val=0.92, thick=1.25, wobble=0.06)
        sc.bezier((0.27, 0.71), (0.34, 0.77), (0.40, 0.79), (0.42, 0.80), layer="line", val=0.92, thick=1.35, wobble=0.06)
        sc.bezier((0.73, 0.71), (0.66, 0.77), (0.60, 0.79), (0.58, 0.80), layer="line", val=0.92, thick=1.35, wobble=0.06)
        sc.arc(0.50, 0.515, 0.185, 0.130, 12, 168, layer="line", val=0.98, thick=1.5, wobble=0.06, steps=16)
        sc.arc(0.405, 0.505, 0.056, 0.028, 16, 164, layer="line", val=1.0, thick=1.5, wobble=0.04, steps=10)
        sc.arc(0.595, 0.505, 0.056, 0.028, 16, 164, layer="line", val=1.0, thick=1.5, wobble=0.04, steps=10)
        sc.arc(0.50, 0.575, 0.044, 0.022, 22, 158, layer="line", val=0.96, thick=1.3, wobble=0.04, steps=8)

        # 5. 胸前象牙白滴蜡圣烛 + 暖金炽白摇曳烛苗！
        ftip = 0.50 + s1 * 0.024
        candle_rect = [(0.435, 0.80), (0.565, 0.80), (0.565, 0.915), (0.435, 0.915)]
        sc.carve_poly(candle_rect, layer="line")
        sc.paint_poly(candle_rect, "#f5ebd6")
        sc.paint_poly([(0.51, 0.80), (0.565, 0.80), (0.565, 0.915), (0.51, 0.915)], "#cbb28b", alpha=0.85)
        sc.poly([(0.435, 0.80), (0.435, 0.915), (0.565, 0.915), (0.565, 0.80)], layer="line", val=1.0, thick=1.5, wobble=0.05)
        sc.arc(0.50, 0.80, 0.065, 0.017, 0, 360, layer="line", val=0.96, thick=1.15, wobble=0.04, steps=10)
        sc.poly([(0.478, 0.815), (0.478, 0.858)], layer="line", val=0.90, thick=1.2, wobble=0.03)
        sc.dot(0.50, 0.742, 4.0, layer="flame", val=0.98)
        flame_drop = [(0.50, 0.785), (0.452, 0.746), (ftip, 0.684), (0.548, 0.746)]
        sc.paint_poly(flame_drop, "#ffbb38", fg=True)
        sc.fill_poly([(0.50, 0.775), (0.472, 0.748), (ftip, 0.704), (0.528, 0.748)], layer="hot", val=1.0)
        sc.poly(flame_drop, layer="line", val=0.80, thick=1.0, closed=True, wobble=0.04)

    elif kind == "oracle":
        # ★★ 照着王选中的 B 纯手绘 1× 实体上色版：霜白银影四翼天使羽翼 + 珍珠白全视圣瞳 + 深海蓝宝石虹膜 + 鎏金星环！★★
        flap = (0.0, -0.026, 0.020)[f]
        glint = (0.76, 1.0, 0.82)[f]
        ecy = 0.54

        # 1. 上下四只天使羽翼实色涂装（霜白上羽 #f7f4ee + 银灰蓝羽尖阴影 #8e9ab8，在苍金门幕里圣洁透亮极清晰！）
        for sgn in (-1, 1):
            up_bone = sc._bezier_pts(
                (0.50 + sgn * 0.17, ecy - 0.04),
                (0.50 + sgn * 0.30, ecy - 0.12 + flap * 0.5),
                (0.50 + sgn * 0.39, ecy - 0.19 + flap),
                (0.50 + sgn * 0.42, ecy - 0.25 + flap),
                steps=12,
            )
            up_edge = [
                (0.50 + sgn * 0.42, ecy - 0.25 + flap),
                (0.50 + sgn * 0.39, ecy - 0.14 + flap * 0.85),
                (0.50 + sgn * 0.33, ecy - 0.15 + flap * 0.75),
                (0.50 + sgn * 0.35, ecy - 0.06 + flap * 0.6),
                (0.50 + sgn * 0.28, ecy - 0.07 + flap * 0.45),
                (0.50 + sgn * 0.28, ecy - 0.01 + flap * 0.25),
                (0.50 + sgn * 0.19, ecy - 0.01),
            ]
            sc.paint_poly(up_bone + up_edge, "#f7f4ed")
            sc.paint_poly([
                (0.50 + sgn * 0.39, ecy - 0.14 + flap * 0.85),
                (0.50 + sgn * 0.33, ecy - 0.15 + flap * 0.75),
                (0.50 + sgn * 0.35, ecy - 0.06 + flap * 0.6),
                (0.50 + sgn * 0.28, ecy - 0.07 + flap * 0.45),
                (0.50 + sgn * 0.28, ecy - 0.01 + flap * 0.25),
                (0.50 + sgn * 0.20, ecy - 0.03),
                (0.50 + sgn * 0.34, ecy - 0.11 + flap * 0.7),
            ], "#9ba6c2", alpha=0.82)
            sc.poly(up_bone, layer="line", val=1.0, thick=1.7, wobble=0.06)
            sc.poly(up_edge, layer="line", val=0.96, thick=1.4, wobble=0.06)

            lo_bone = sc._bezier_pts(
                (0.50 + sgn * 0.17, ecy + 0.04),
                (0.50 + sgn * 0.30, ecy + 0.06 - flap * 0.4),
                (0.50 + sgn * 0.39, ecy + 0.14 - flap * 0.8),
                (0.50 + sgn * 0.39, ecy + 0.25 - flap),
                steps=12,
            )
            lo_edge = [
                (0.50 + sgn * 0.39, ecy + 0.25 - flap),
                (0.50 + sgn * 0.32, ecy + 0.18 - flap * 0.75),
                (0.50 + sgn * 0.28, ecy + 0.22 - flap * 0.7),
                (0.50 + sgn * 0.22, ecy + 0.14 - flap * 0.45),
                (0.50 + sgn * 0.17, ecy + 0.09),
            ]
            sc.paint_poly(lo_bone + lo_edge, "#ede8df")
            sc.paint_poly(lo_edge + [(0.50 + sgn * 0.30, ecy + 0.12 - flap * 0.5)], "#8591b0", alpha=0.78)
            sc.poly(lo_bone, layer="line", val=0.98, thick=1.6, wobble=0.06)
            sc.poly(lo_edge, layer="line", val=0.94, thick=1.35, wobble=0.06)

        # 2. 中央珍珠白杏仁圣瞳 + 深海蓝宝石虹膜 + 璀璨高光！
        eye_top = sc._bezier_pts((0.24, ecy), (0.37, ecy - 0.135), (0.63, ecy - 0.135), (0.76, ecy), steps=14)
        eye_bot = sc._bezier_pts((0.76, ecy), (0.63, ecy + 0.135), (0.37, ecy + 0.135), (0.24, ecy), steps=14)
        eye_poly = eye_top + eye_bot
        sc.carve_poly(eye_poly, layer="line")
        sc.paint_poly(eye_poly, "#fffdf7")
        # 眼睑上方一抹极淡冷蓝阴影增加球体立体感
        sc.paint_poly(eye_top + [(0.62, ecy - 0.04), (0.38, ecy - 0.04)], "#cfd8eb", alpha=0.65)
        # 皇家蓝宝石虹膜（双层冷蓝宝石光泽，对比金色门幕神圣到窒息！）
        sc.paint_ellipse(0.50, ecy, 0.122, 0.088, "#1f4da3")
        sc.paint_ellipse(0.50, ecy + 0.014, 0.095, 0.064, "#4fa8ff", alpha=0.88)
        # 黑墨眼框 + 瞳孔 + 璀璨白高光
        sc.poly(eye_top, layer="line", val=1.0, thick=1.85, wobble=0.05)
        sc.poly(eye_bot, layer="line", val=1.0, thick=1.85, wobble=0.05)
        sc.arc(0.50, ecy, 0.124, 0.088, 0, 360, layer="line", val=0.96, thick=1.25, wobble=0.04, steps=18)
        sc.fill_ellipse(0.50, ecy, 0.066, 0.048, layer="line", val=1.0)
        sc.carve_ellipse(0.464, ecy - 0.018, 0.030, 0.022, layer="line")
        sc.dot(0.464, ecy - 0.018, 1.65, layer="hot", val=1.0)
        sc.dot(0.54, ecy + 0.022, 0.90, layer="hot", val=glint)

        # 3. 眼顶纤细金环（加极细黑边衬托，在金门幕里依然清脆！）+ 上下四芒圣星中轴！
        sc.arc(0.50, ecy - 0.15 + bob * 0.45, 0.135, 0.028, 0, 360, layer="line", val=0.85, thick=2.1, wobble=0.04, steps=16)
        sc.arc(0.50, ecy - 0.15 + bob * 0.45, 0.135, 0.026, 0, 360, layer="hot", val=0.98, thick=1.0, wobble=0.03, steps=16)
        ty = ecy - 0.28 + bob * 0.5
        sc.poly([(0.50, ty - 0.055), (0.50, ty + 0.095)], layer="line", val=0.78, thick=2.2, wobble=0.03)
        sc.poly([(0.445, ty), (0.555, ty)], layer="line", val=0.78, thick=2.2, wobble=0.03)
        sc.poly([(0.50, ty - 0.055), (0.50, ty + 0.095)], layer="hot", val=0.98, thick=1.15, wobble=0.03)
        sc.poly([(0.445, ty), (0.555, ty)], layer="hot", val=0.98, thick=1.15, wobble=0.03)
        sc.dot(0.50, ty, 1.5, layer="hot", val=1.0)
        by = ecy + 0.22 - bob * 0.45
        sc.poly([(0.50, ecy + 0.12), (0.50, by + 0.07)], layer="line", val=0.94, thick=1.35, wobble=0.04)
        sc.paint_poly([(0.50, by - 0.038), (0.54, by), (0.50, by + 0.038), (0.46, by)], "#4fa8ff", fg=True)
        sc.poly([(0.50, by - 0.038), (0.54, by), (0.50, by + 0.038), (0.46, by)], layer="line", val=0.95, thick=1.1, closed=True, wobble=0.03)
        sc.dot(0.50, by, 1.1, layer="hot", val=1.0)
        sc.dot(0.35, ty + 0.03, 1.0, layer="hot", val=glint)
        sc.dot(0.65, ty + 0.03, 1.0, layer="hot", val=glint)

    elif kind == "shop":
        # ★★ 照着王选中的 B 纯手绘 1× 实体上色版：丝绒暗紫大尖顶兜帽 + 软萌暖肤眨眼笑脸 + 暖革绑红绳大钱袋！★★
        tilt = (0.0, 0.015, -0.014)[f]
        bag_bob = (0.0, -0.014, 0.010)[f]
        glint = (0.78, 1.0, 0.82)[f]

        # 1. 丝绒暗紫红大尖顶兜帽 + 披风实色涂装（在幽青鬼火门幕上形成绝美冷暖撞色！）
        h1 = sc._bezier_pts((0.20 + tilt, 0.64), (0.15 + tilt, 0.37), (0.30 + tilt, 0.20 + bob), (0.53 + tilt, 0.21 + bob), steps=12)
        h2 = sc._bezier_pts((0.53 + tilt, 0.21 + bob), (0.75 + tilt, 0.22 + bob), (0.84 + tilt, 0.31 + bob), (0.86 + tilt * 1.3, 0.42 + bob), steps=10)
        h3 = sc._bezier_pts((0.86 + tilt * 1.3, 0.42 + bob), (0.78 + tilt, 0.46 + bob), (0.79 + tilt, 0.56 + bob), (0.73 + tilt, 0.65), steps=10)
        hood_poly = h1 + h2 + h3 + [(0.78, 0.84), (0.73, 0.88), (0.25, 0.88), (0.19, 0.80)]
        sc.paint_poly(hood_poly, "#451e4d")
        # 兜帽顶光丝绒紫高光 + 帽檐深暗紫阴影
        sc.paint_poly(h1[:9] + h2[:6] + [(0.62 + tilt, 0.31 + bob), (0.32 + tilt, 0.35 + bob)], "#70347a", alpha=0.85)
        sc.paint_ellipse(0.50 + tilt, 0.48 + bob, 0.215, 0.145, "#210c29")

        # 2. 可爱暖象牙小脸蛋 + 浅粉小腮红 + 俏皮眨眼！
        sc.paint_ellipse(0.50 + tilt, 0.51 + bob, 0.185, 0.118, "#f7e0cb")
        sc.paint_ellipse(0.50 + tilt, 0.475 + bob, 0.14, 0.065, "#fff2e3", alpha=0.65)
        sc.paint_dot(0.375 + tilt, 0.535 + bob, 1.5, "#eb9894", alpha=0.58)
        sc.paint_dot(0.625 + tilt, 0.535 + bob, 1.5, "#eb9894", alpha=0.58)
        # 几缕极简深棕短刘海点缀帽檐（增添 Q 萌灵气又不杂乱！）
        sc.paint_poly([
            (0.32 + tilt, 0.44 + bob), (0.42 + tilt, 0.38 + bob), (0.60 + tilt, 0.38 + bob),
            (0.68 + tilt, 0.44 + bob), (0.58 + tilt, 0.44 + bob), (0.50 + tilt, 0.46 + bob), (0.40 + tilt, 0.43 + bob),
        ], "#36202e")

        # 黑墨轮廓收边
        sc.poly(h1, layer="line", val=1.0, thick=1.85, wobble=0.08)
        sc.poly(h2, layer="line", val=1.0, thick=1.75, wobble=0.08)
        sc.poly(h3, layer="line", val=0.98, thick=1.65, wobble=0.08)
        sc.arc(0.50 + tilt, 0.48 + bob, 0.215, 0.145, 165, 375, layer="line", val=1.0, thick=1.6, wobble=0.06, steps=16)
        sc.arc(0.50 + tilt, 0.51 + bob, 0.19, 0.12, 15, 165, layer="line", val=0.96, thick=1.5, wobble=0.06, steps=14)
        sc.bezier((0.23, 0.64), (0.19, 0.74), (0.20, 0.83), (0.25, 0.88), layer="line", val=0.94, thick=1.55, wobble=0.06)
        sc.bezier((0.72, 0.64), (0.78, 0.72), (0.79, 0.81), (0.73, 0.88), layer="line", val=0.94, thick=1.55, wobble=0.06)

        # 左眼圆亮金棕萌眼 + 右眼俏皮弯弧眨眼 + 得意小歪嘴
        sc.dot(0.415 + tilt, 0.49 + bob, 2.4, layer="line", val=1.0)
        sc.paint_dot(0.42 + tilt, 0.495 + bob, 1.35, "#ffba3b", fg=True)
        sc.dot(0.405 + tilt, 0.482 + bob, 1.1, layer="hot", val=1.0)
        sc.arc(0.595 + tilt, 0.502 + bob, 0.055, 0.030, 200, 340, layer="line", val=1.0, thick=1.65, wobble=0.04, steps=10)
        sc.arc(0.505 + tilt, 0.556 + bob, 0.062, 0.028, 15, 155, layer="line", val=1.0, thick=1.45, wobble=0.04, steps=8)

        # 3. 怀抱鼓鼓暖棕皮革大钱袋 + 绯红扎绳 + 闪亮黄金古币徽记！
        bx, by = 0.48 + tilt * 0.4, 0.775 + bag_bob
        sack_top = [
            (bx - 0.065, by - 0.11),
            (bx - 0.10, by - 0.165),
            (bx - 0.01, by - 0.148),
            (bx + 0.05, by - 0.172),
            (bx + 0.10, by - 0.152),
            (bx + 0.065, by - 0.11),
        ]
        sc.carve_ellipse(bx, by, 0.195, 0.122, layer="line")
        sc.paint_poly(sack_top, "#d99e4e")
        sc.paint_ellipse(bx, by, 0.192, 0.120, "#c98638")
        sc.paint_ellipse(bx - 0.04, by - 0.03, 0.12, 0.072, "#f0bd6e", alpha=0.88)
        sc.paint_ellipse(bx + 0.04, by + 0.05, 0.13, 0.058, "#824c1b", alpha=0.65)
        # 袋身黑墨轮廓 + 绯红束口绳结 + 两侧紫袖小手！
        sc.arc(bx, by, 0.195, 0.122, -45, 225, layer="line", val=1.0, thick=1.75, wobble=0.06, steps=18)
        sc.poly(sack_top, layer="line", val=0.98, thick=1.45, wobble=0.05)
        sc.paint_line([(bx - 0.08, by - 0.105), (bx + 0.08, by - 0.105)], "#d93440", thick=2.4, fg=True)
        sc.poly([(bx - 0.08, by - 0.112), (bx + 0.08, by - 0.112)], layer="line", val=0.90, thick=0.9, wobble=0.03)
        # 两侧护袋紫袖小手
        sc.paint_ellipse(bx - 0.185, by + 0.01, 0.048, 0.048, "#5e2969")
        sc.paint_ellipse(bx + 0.185, by + 0.01, 0.048, 0.048, "#5e2969")
        sc.arc(bx - 0.185, by + 0.01, 0.048, 0.048, -75, 100, layer="line", val=0.98, thick=1.5, wobble=0.04, steps=8)
        sc.arc(bx + 0.185, by + 0.01, 0.048, 0.048, 80, 255, layer="line", val=0.98, thick=1.5, wobble=0.04, steps=8)
        # 袋腹闪亮黄金古币印记！
        coin_pts = [(bx, by - 0.046), (bx + 0.054, by + 0.005), (bx, by + 0.056), (bx - 0.054, by + 0.005)]
        sc.paint_poly(coin_pts, "#ffd447", fg=True)
        sc.poly(coin_pts, layer="line", val=0.95, thick=1.1, closed=True, wobble=0.03)
        sc.dot(bx, by + 0.005, 1.35, layer="hot", val=glint)

    elif kind == "boss":
        # ★★ 实体上色版万魔殿熔炉魔王：焦黑重甲巨首 + 滚烫熔金尖冠与灼热角尖 + 喷涌白金熔炉铁栅大嘴！★★
        roar = (0.0, 0.032, 0.014)[f]

        # 1. 粗壮黑曜巨角（角根黑铁、角尖炽红熔金！）
        for sgn in (-1, 1):
            horn_poly = [
                (0.5 + sgn * 0.18, 0.43 + bob),
                (0.5 + sgn * 0.35, 0.36 + bob),
                (0.5 + sgn * 0.44, 0.19 + bob + s1 * 0.015),
                (0.5 + sgn * 0.36, 0.27 + bob),
                (0.5 + sgn * 0.22, 0.35 + bob),
            ]
            sc.paint_poly(horn_poly, "#26141c")
            sc.paint_poly([
                (0.5 + sgn * 0.35, 0.31 + bob),
                (0.5 + sgn * 0.44, 0.19 + bob + s1 * 0.015),
                (0.5 + sgn * 0.36, 0.26 + bob),
            ], "#ff7624", alpha=0.95)
            sc.poly(horn_poly, layer="line", val=1.0, thick=1.7, closed=True, wobble=0.10)

        # 2. 熔金三尖哥特铁王冠（实体暖金 + 亮金高光！）
        crown_poly = [
            (0.31, 0.38 + bob), (0.34, 0.23 + bob), (0.43, 0.32 + bob),
            (0.50, 0.18 + bob), (0.57, 0.32 + bob), (0.66, 0.23 + bob), (0.69, 0.38 + bob),
        ]
        sc.paint_poly(crown_poly, "#d9821e")
        sc.paint_poly([(0.34, 0.23 + bob), (0.43, 0.32 + bob), (0.50, 0.18 + bob), (0.56, 0.33 + bob), (0.35, 0.34 + bob)], "#ffd95e", alpha=0.88)
        sc.poly(crown_poly, layer="line", val=1.0, thick=1.65, closed=True, wobble=0.10)

        # 3. 实体焦黑熔炉铁盔大头（黑铁主体 + 铁灰高光棱面，像精英门一样厚重压迫！）
        sc.paint_ellipse(0.50, 0.58 + bob, 0.32, 0.23, "#1c1017")
        sc.paint_ellipse(0.47, 0.49 + bob, 0.22, 0.10, "#3b232e", alpha=0.82)
        sc.arc(0.50, 0.58 + bob, 0.32, 0.23, 0, 360, layer="line", val=1.0, thick=1.95, wobble=0.14, steps=24)

        # 4. 炙亮熔炉怒目三角眼 + 喷火铁栅炉膛大嘴！
        for sgn in (-1, 1):
            eye_p = [(0.5 + sgn * 0.06, 0.51 + bob), (0.5 + sgn * 0.25, 0.45 + bob), (0.5 + sgn * 0.21, 0.54 + bob)]
            sc.paint_poly(eye_p, "#ff9e2b", fg=True)
            sc.fill_poly([(0.5 + sgn * 0.10, 0.51 + bob), (0.5 + sgn * 0.22, 0.47 + bob), (0.5 + sgn * 0.19, 0.525 + bob)], layer="hot", val=1.0)
            sc.poly(eye_p, layer="line", val=0.96, thick=1.2, closed=True, wobble=0.06)

        mouth_p = [(0.29, 0.61 + bob), (0.71, 0.61 + bob), (0.66, 0.77 + roar), (0.34, 0.77 + roar)]
        sc.paint_poly(mouth_p, "#ff6c1a", fg=True)
        sc.paint_poly([(0.34, 0.63 + bob), (0.66, 0.63 + bob), (0.62, 0.74 + roar), (0.38, 0.74 + roar)], "#ffe05c", fg=True)
        sc.fill_poly([(0.40, 0.66 + bob), (0.60, 0.66 + bob), (0.58, 0.72 + roar), (0.42, 0.72 + roar)], layer="hot", val=0.92)
        # 粗黑垂直熔炉铁栅（彻底压在白炽烈焰之前，三道黑铁栅栏清晰利落！）
        sc.poly(mouth_p, layer="line", val=1.0, thick=1.7, closed=True, wobble=0.06)
        for ox in (0.39, 0.50, 0.61):
            bar_poly = [(ox - 0.016, 0.61 + bob), (ox + 0.016, 0.61 + bob), (ox + 0.016, 0.77 + roar), (ox - 0.016, 0.77 + roar)]
            sc.carve_poly(bar_poly, layer="hot")
            sc.paint_line([(ox, 0.61 + bob), (ox, 0.77 + roar)], "#15090e", thick=2.3, fg=True)
        # 炉口下方三条翻涌白金烈焰舌
        for ox, sway in [(0.36, s1 * 0.03), (0.50, -s2 * 0.03), (0.64, s2 * 0.03)]:
            sc.poly([(ox, 0.76 + roar), (ox + sway, 0.90 + roar * 0.3)], layer="flame", val=1.0, thick=2.8, wobble=0.10)
            sc.poly([(ox, 0.77 + roar), (ox + sway * 0.8, 0.86 + roar * 0.3)], layer="hot", val=0.95, thick=1.35, wobble=0.08)

    elif kind == "bloodtide":
        # ★★ 实体上色版血月潮汐：保留王超爱的血月构图，升级为苍白象牙实心弯月 + 鲜红亮晶血泪 + 焦黑实心小鬼手！★★
        # 1. 实心苍白象牙弯月（差集精确上色，零镂空、一眼夺目！）
        moon_outer = sc._raster_ellipse_mask(0.48, 0.37, 0.225, 0.155)
        moon_cut = sc._raster_ellipse_mask(0.575, 0.335, 0.175, 0.125)
        crescent_mask = moon_outer & (~moon_cut)
        sc._apply_paint_mask(crescent_mask, "#f5dfd8")
        # 弯月内弧一抹柔绯红阴影 + 外缘清白月光
        inner_sh = moon_outer & (~sc._raster_ellipse_mask(0.555, 0.345, 0.155, 0.110))
        sc._apply_paint_mask(crescent_mask & (~inner_sh), "#cfa0aa", alpha=0.65)
        sc.arc(0.48, 0.37, 0.225, 0.155, 34, 256, layer="line", val=1.0, thick=1.85, wobble=0.12)
        sc.arc(0.575, 0.335, 0.175, 0.125, 76, 224, layer="line", val=0.98, thick=1.55, wobble=0.12)
        # 弯月肚子里一只楚楚可怜的猩红亮瞳 + 白高光
        sc.dot(0.375, 0.38, 2.0, layer="line", val=1.0)
        sc.paint_dot(0.375, 0.38, 1.3, "#ff3859", fg=True)
        sc.dot(0.368, 0.372, 0.85, layer="hot", val=1.0)

        # 2. 三滴晶莹鲜红血泪珠（黑边 + 宝石红芯 + 亮白反光点！）
        for k, bx in enumerate((0.35, 0.51, 0.66)):
            by = 0.52 + ((f + k) % 3) * 0.044
            drop_pts = [(bx, by - 0.045), (bx + 0.042, by + 0.008), (bx, by + 0.036), (bx - 0.042, by + 0.008)]
            sc.paint_poly(drop_pts, "#ff2b4a", fg=True)
            sc.poly(drop_pts, layer="line", val=0.95, thick=1.15, closed=True, wobble=0.04)
            sc.dot(bx - 0.012, by - 0.005, 0.95, layer="hot", val=1.0)

        # 3. 下方三只实体焦黑剪影小鬼手（粗实黑墨填充 + 微微暗紫骨节高光，压场稳重！）
        for hx, h_top, ph in [(0.28, 0.70, s1), (0.50, 0.65, s2), (0.72, 0.71, -s1)]:
            sw = ph * 0.032
            wx, wy = hx + sw, h_top + 0.06
            sc.fill_poly([(hx - 0.04, 0.95), (hx + 0.04, 0.95), (wx + 0.045, wy + 0.02), (wx - 0.045, wy + 0.02)], layer="line", val=1.0)
            sc.dot(wx, wy, 3.0, layer="line", val=1.0)
            sc.paint_dot(wx - 0.01, wy - 0.01, 1.2, "#592840", fg=True, alpha=0.85)
            for fo, fy in [(-0.08, -0.025), (0.0, -0.072), (0.08, -0.025)]:
                sc.poly([(wx, wy), (wx + fo, wy + fy)], layer="line", val=0.98, thick=1.7, wobble=0.08)

    elif kind == "treasure":
        # ★★ 实体上色版鎏金圣棺：深红木实色宝箱 + 耀金铁箍锁扣 + 象牙洁白双翼（在亮金门幕上高反差极清楚！）★★
        flap = (0.0, -0.036, 0.020)[f]
        # 1. 左右象牙白天使小翼（带银灰羽底影）
        for sgn in (-1, 1):
            w_pts = [
                (0.5 + sgn * 0.21, 0.59), (0.5 + sgn * 0.42, 0.40 + flap),
                (0.5 + sgn * 0.37, 0.56 + flap), (0.5 + sgn * 0.28, 0.66 + flap),
            ]
            sc.paint_poly(w_pts, "#f7f1e6")
            sc.paint_poly([
                (0.5 + sgn * 0.37, 0.56 + flap), (0.5 + sgn * 0.28, 0.66 + flap),
                (0.5 + sgn * 0.22, 0.60), (0.5 + sgn * 0.33, 0.53 + flap * 0.7),
            ], "#b5a694", alpha=0.82)
            sc.poly(w_pts, layer="line", val=0.98, thick=1.6, closed=True, wobble=0.10)

        # 2. 顶部射出三道神圣圣光金芒
        for idx_r, ang_d in enumerate((-125, -90, -55)):
            a = math.radians(ang_d)
            rlen = 0.24 if ((idx_r + f) % 2 == 0) else 0.17
            sc.poly([(0.50 + math.cos(a) * 0.11, 0.50 + math.sin(a) * 0.11), (0.50 + math.cos(a) * rlen, 0.50 + math.sin(a) * rlen)], layer="line", val=0.72, thick=2.4, wobble=0.04)
            sc.poly([(0.50 + math.cos(a) * 0.11, 0.50 + math.sin(a) * 0.11), (0.50 + math.cos(a) * rlen, 0.50 + math.sin(a) * rlen)], layer="hot", val=1.0, thick=1.3, wobble=0.04)

        # 3. 深红木实体宝箱体 + 拱形箱盖 + 灿金箍条与大锁扣！
        lid_pts = [(0.27, 0.58)] + [
            (0.50 + math.cos(math.radians(a)) * 0.23, 0.58 + math.sin(math.radians(a)) * 0.13)
            for a in range(180, 361, 15)
        ] + [(0.73, 0.58)]
        body_pts = [(0.27, 0.58), (0.29, 0.81), (0.71, 0.81), (0.73, 0.58)]
        sc.paint_poly(lid_pts, "#874320")
        sc.paint_poly([(0.33, 0.51), (0.67, 0.51), (0.64, 0.47), (0.36, 0.47)], "#b05c2e", alpha=0.88)
        sc.paint_poly(body_pts, "#592812")
        sc.paint_poly([(0.29, 0.72), (0.71, 0.72), (0.71, 0.81), (0.29, 0.81)], "#361508", alpha=0.82)
        # 灿金包边纵铁箍与中缝横带
        for gx in (0.35, 0.65):
            sc.paint_line([(gx, 0.46), (gx, 0.81)], "#ffcf42", thick=2.6)
        sc.paint_line([(0.27, 0.585), (0.73, 0.585)], "#ffe066", thick=2.8)
        # 黑墨硬边收口
        sc.poly(body_pts, layer="line", val=1.0, thick=1.8, closed=True, wobble=0.08)
        sc.arc(0.50, 0.58, 0.23, 0.13, 180, 360, layer="line", val=1.0, thick=1.8, wobble=0.08)
        # 居中大金锁牌 + 白亮反光
        lock_pts = [(0.45, 0.55), (0.55, 0.55), (0.54, 0.66), (0.46, 0.66)]
        sc.paint_poly(lock_pts, "#ffe466", fg=True)
        sc.poly(lock_pts, layer="line", val=0.98, thick=1.15, closed=True, wobble=0.03)
        sc.dot(0.50, 0.60, 1.3, layer="hot", val=1.0)

    elif kind == "event":
        # ★★ 实体上色版暗黑奇遇：左月白哭脸瓷面 × 右暗夜曜黑笑脸假面 + 顶部实体古金大问号！★★
        tilt = (0.0, 0.022, -0.022)[f]

        # 1. 顶部悬浮灿金问号（带厚黑描边，在幽紫门幕里耀眼夺目！）
        q_arc = [
            (0.50 + tilt + math.cos(math.radians(a)) * 0.095, 0.24 + math.sin(math.radians(a)) * 0.068)
            for a in range(195, 396, 16)
        ]
        q_stem = [(0.58 + tilt, 0.27), (0.50 + tilt, 0.33), (0.50 + tilt, 0.365)]
        sc.poly(q_arc, layer="line", val=1.0, thick=3.3, wobble=0.06)
        sc.poly(q_stem, layer="line", val=1.0, thick=3.1, wobble=0.06)
        sc.paint_line(q_arc, "#ffd64a", thick=1.75, fg=True)
        sc.paint_line(q_stem, "#ffd64a", thick=1.65, fg=True)
        sc.dot(0.50 + tilt, 0.41, 2.3, layer="line", val=1.0)
        sc.paint_dot(0.50 + tilt, 0.41, 1.45, "#ffe46e", fg=True)
        sc.dot(0.50 + tilt, 0.405, 0.85, layer="hot", val=1.0)

        # 2. 半白半黑哥特双面剧场假面！（戏剧张力拉满！）
        mask_all = sc._raster_ellipse_mask(0.50, 0.64, 0.275, 0.195)
        yy, xx = np.mgrid[0:sc.H, 0:sc.W].astype(np.float32)
        mid_x, _ = sc._to_px(0.50, 0.64)
        left_half = mask_all & (xx <= mid_x)
        right_half = mask_all & (xx > mid_x)
        # 左半：冷月白瓷 + 浅蓝灰影
        sc._apply_paint_mask(left_half, "#edf2fa")
        sc._apply_paint_mask(left_half & sc._raster_ellipse_mask(0.44, 0.72, 0.20, 0.12), "#b4c3de", alpha=0.72)
        # 右半：暗夜深紫曜黑 + 额角冷紫高光
        sc._apply_paint_mask(right_half, "#211033")
        sc._apply_paint_mask(right_half & sc._raster_ellipse_mask(0.58, 0.54, 0.16, 0.08), "#422163", alpha=0.82)
        # 外框与中分缝黑墨线
        sc.arc(0.50, 0.64, 0.275, 0.195, 0, 360, layer="line", val=1.0, thick=1.85, wobble=0.10, steps=22)
        sc.poly([(0.50, 0.445), (0.50, 0.835)], layer="line", val=0.95, thick=1.35, wobble=0.05)

        # 左哭哭眼 + 冰蓝宝石泪滴！
        sc.arc(0.375, 0.61, 0.056, 0.028, 15, 165, layer="line", val=1.0, thick=1.55, wobble=0.04)
        ty_d = 0.685 + f * 0.022
        sc.dot(0.36, ty_d, 2.0, layer="line", val=0.92)
        sc.paint_dot(0.36, ty_d, 1.4, "#5ceeff", fg=True)
        sc.dot(0.355, ty_d - 0.008, 0.75, layer="hot", val=1.0)
        # 右狡黠金亮眼 + 鎏金歪笑嘴！
        sc.paint_dot(0.625, 0.60, 2.2, "#ffd947", fg=True)
        sc.dot(0.625, 0.598, 1.2, layer="hot", val=1.0)
        smile_pts = [
            (0.60 + math.cos(math.radians(a)) * 0.085, 0.695 + math.sin(math.radians(a)) * 0.044)
            for a in range(18, 146, 16)
        ]
        sc.paint_line(smile_pts, "#ffe066", thick=1.65, fg=True)

    else:  # combat
        # ★★ 照着王选中的 A 纯手绘 1× 实体上色版：精钢古铜交叉双宽剑 + 暖象牙实色裂纹骷髅 + 纯黑桃心左眼窝 & 圆右眼窝！★★
        glint = (0.72, 1.0, 0.78)[f]

        # 1. 背后交叉双宽剑实体上色（寒钢灰蓝剑身 + 亮银剑刃 + 绯红皮革柄 + 古金护手剑首！）
        for sgn in (-1, 1):
            pom_x, pom_y = 0.50 + sgn * 0.34, 0.26 + bob * 0.5
            grd_x, grd_y = 0.50 + sgn * 0.24, 0.36 + bob * 0.5
            tip_x, tip_y = 0.50 - sgn * 0.32, 0.84 + bob * 0.5
            blade_poly = [
                (grd_x - sgn * 0.038, grd_y + 0.026),
                (tip_x - sgn * 0.022, tip_y - 0.038),
                (tip_x, tip_y),
                (tip_x + sgn * 0.044, tip_y - 0.015),
                (grd_x + sgn * 0.038, grd_y - 0.022),
            ]
            # 实色钢剑身 + 亮银上脊
            sc.paint_poly(blade_poly, "#869ab8")
            sc.paint_line([(grd_x, grd_y), (tip_x, tip_y)], "#dce8fa", thick=1.8)
            # 绯红握柄 + 古金护手 & 剑首
            sc.paint_line([(pom_x, pom_y), (grd_x, grd_y)], "#8f242c", thick=2.8)
            sc.paint_line([(grd_x - sgn * 0.068, grd_y - 0.048), (grd_x + sgn * 0.078, grd_y + 0.048)], "#e0a238", thick=3.2)
            sc.paint_dot(pom_x, pom_y, 2.5, "#f0bd4f")

            # 黑墨精勾轮廓
            sc.poly([(pom_x, pom_y), (grd_x, grd_y)], layer="line", val=1.0, thick=1.6, wobble=0.05)
            sc.dot(pom_x, pom_y, 2.1, layer="line", val=0.95)
            sc.paint_dot(pom_x, pom_y, 1.35, "#ffd966", fg=True)
            sc.poly([
                (grd_x - sgn * 0.068, grd_y - 0.048),
                (grd_x + sgn * 0.078, grd_y + 0.048),
            ], layer="line", val=1.0, thick=1.7, wobble=0.05)
            sc.paint_line([(grd_x - sgn * 0.055, grd_y - 0.038), (grd_x + sgn * 0.065, grd_y + 0.038)], "#f2bd4e", thick=1.25, fg=True)
            sc.poly(blade_poly, layer="line", val=1.0, thick=1.5, closed=True, wobble=0.05)
            sc.dot(tip_x, tip_y, 1.1, layer="hot", val=glint)

        # 2. 前方居中暖象牙实色小骷髅头（彻底压住背后双剑，立体温润、桃心眼窝瞬间暴击！）
        jaw_poly = [
            (0.275, 0.585 + bob),
            (0.35, 0.658 + bob),
            (0.37, 0.732 + bob),
            (0.63, 0.732 + bob),
            (0.65, 0.658 + bob),
            (0.725, 0.585 + bob),
        ]
        sc.carve_ellipse(0.50, 0.51 + bob, 0.255, 0.17, layer="line")
        sc.carve_poly(jaw_poly, layer="line")
        # 象牙骨色底 + 颅顶奶白高光 + 下颌骨影
        sc.paint_ellipse(0.50, 0.51 + bob, 0.252, 0.168, "#ede4d3")
        sc.paint_poly(jaw_poly, "#e3d8c3")
        sc.paint_ellipse(0.46, 0.44 + bob, 0.17, 0.088, "#fffcf5", alpha=0.88)
        sc.paint_poly([(0.36, 0.67 + bob), (0.64, 0.67 + bob), (0.63, 0.732 + bob), (0.37, 0.732 + bob)], "#bfb39f", alpha=0.72)

        # 黑墨骷髅轮廓 + 门牙竖缝 + 右额小闪电裂纹
        sc.arc(0.50, 0.51 + bob, 0.255, 0.17, 152, 388, layer="line", val=1.0, thick=1.9, wobble=0.08, steps=22)
        sc.poly(jaw_poly, layer="line", val=1.0, thick=1.75, wobble=0.06)
        sc.poly([(0.455, 0.682 + bob), (0.455, 0.732 + bob)], layer="line", val=0.96, thick=1.3, wobble=0.03)
        sc.poly([(0.545, 0.682 + bob), (0.545, 0.732 + bob)], layer="line", val=0.96, thick=1.3, wobble=0.03)
        sc.poly([
            (0.60, 0.355 + bob),
            (0.562, 0.405 + bob),
            (0.60, 0.425 + bob),
            (0.565, 0.46 + bob),
        ], layer="line", val=0.98, thick=1.25, wobble=0.03)

        # 3. 标志性纯黑桃心左眼窝 + 纯黑圆右眼窝 + 倒心鼻孔 + 额角亮白反光！
        sc.fill_heart(0.385, 0.548 + bob, 0.098, 0.078, layer="line", val=1.0)
        sc.carve_poly([(0.385, 0.492 + bob), (0.365, 0.472 + bob), (0.405, 0.472 + bob)], layer="line")
        sc.fill_ellipse(0.62, 0.548 + bob, 0.078, 0.062, layer="line", val=1.0)
        sc.arc(0.355, 0.42 + bob, 0.032, 0.018, 210, 350, layer="hot", val=glint * 0.9, thick=1.05, wobble=0.02, steps=6)
        sc.fill_poly([(0.50, 0.594 + bob), (0.472, 0.640 + bob), (0.528, 0.640 + bob)], layer="line", val=1.0)


def build_portal_apparition_3f(kind: str, cfg: dict, W: int, H: int, cx: float, inner_half_w: float, apex_y: float, base_y: float, portal_mask: np.ndarray):
    glow_lo = hex2rgb(cfg["glow_lo"])
    glow_mid = hex2rgb(cfg["glow_mid"])
    glow_hi = hex2rgb(cfg["glow_hi"])
    # 篝火圣母采用极其温润圣洁的象牙金白核心；精英恶鬼采用烈焰白金核心！
    warm_core = hex2rgb("#fff5cf") if kind == "campfire" else None

    strip = Image.new("RGBA", (W * 3, H), (0, 0, 0, 0))
    f1_img = None
    for f in range(3):
        sc = ArchSketchCanvas(W, H, cx, inner_half_w, apex_y, base_y, seed=cfg["seed"] * 31 + f * 97)
        draw_apparition_frame(kind, sc, f)
        frame_img = sc.render_rgba(portal_mask, glow_lo, glow_mid, glow_hi, warm_core_tint=warm_core)
        strip.paste(frame_img, (f * W, 0))
        if f == 1:
            f1_img = frame_img
    return strip, f1_img


def build_dual_layer_ground_fissure():
    W, H = 136, 26
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = (W - 1) * 0.5, H * 0.52
    nx = (xx - cx) / (W * 0.44)
    ny = (yy - cy) / (H * 0.34)

    n1 = make_noise(H, W, 3.2, 881)
    n2 = make_noise(H, W, 1.2, 882)
    jag = (n1 - 0.5) * 0.72 + (n2 - 0.5) * 0.34

    chasm_d = np.sqrt((nx * 0.96) ** 2 + (ny + jag * 0.55) ** 2)
    pit_mask = chasm_d < 0.94
    glow_core = np.clip((0.68 - chasm_d) / 0.50, 0.0, 1.0)
    side_crack = (np.abs(ny + jag * 0.9) < 0.14) & (np.abs(nx) < 1.05)

    back = np.zeros((H, W, 4), dtype=np.uint8)
    back[pit_mask | side_crack] = [7, 6, 14, 238]
    glow = np.zeros((H, W, 4), dtype=np.uint8)
    g_sig = np.clip(glow_core + side_crack.astype(np.float32) * 0.55 * (1.0 - np.abs(nx) * 0.8), 0.0, 1.0)
    glow[:, :, 0] = 255
    glow[:, :, 1] = 248
    glow[:, :, 2] = 235
    glow[:, :, 3] = np.clip(g_sig * 255.0, 0, 255).astype(np.uint8)

    Image.fromarray(back, mode="RGBA").save(OUT_DIR / "gate_fissure_back.png")
    Image.fromarray(glow, mode="RGBA").save(OUT_DIR / "gate_fissure_glow.png")

    stone_ramp = [hex2rgb(c) for c in PALETTES["combat"]["stone"]]
    lip_h = np.zeros((H, W), dtype=np.float32)
    lip_mask = np.zeros((H, W), dtype=bool)
    rng = np.random.default_rng(909)
    rock_specs = [
        (24, 15, 9, 5), (36, 17, 11, 6), (50, 18, 9, 5),
        (68, 19, 12, 5), (85, 18, 10, 5), (99, 17, 11, 6), (112, 15, 8, 5),
    ]
    for rx, ry, rw, rh in rock_specs:
        ang = float(rng.uniform(-0.22, 0.22))
        dxr = (xx - rx) * math.cos(ang) - (yy - ry) * math.sin(ang)
        dyr = (xx - rx) * math.sin(ang) + (yy - ry) * math.cos(ang)
        d = np.abs(dxr) / rw + np.abs(dyr) / rh + (n2 - 0.5) * 0.35
        rm = d < 0.95
        h_val = np.clip(1.0 - d, 0.0, 1.0) * 0.85 + 0.15
        lip_h = np.where(rm, np.maximum(lip_h, h_val), lip_h)
        lip_mask |= rm

    gy, gx = np.gradient(gaussian_filter(lip_h, sigma=0.6))
    bayer = np.tile(BAYER4, (H // 4 + 1, W // 4 + 1))[:H, :W]
    shade = np.clip(0.36 + lip_h * 0.45 - gx * 0.5 - gy * 0.8, 0.0, 1.0)
    s_idx = np.clip(np.round(shade * 6.0 + bayer * 0.6).astype(np.int32), 0, 6)

    lip_rgb = np.zeros((H, W, 3), dtype=np.uint8)
    for i in range(7):
        lip_rgb[lip_mask & (s_idx == i)] = stone_ramp[i]
    padded = np.pad(lip_mask, 1, mode="constant", constant_values=False)
    outline = lip_mask & ~(padded[:-2, 1:-1] & padded[2:, 1:-1] & padded[1:-1, :-2] & padded[1:-1, 2:])
    lip_rgb[outline] = stone_ramp[0]
    lip_a = np.where(lip_mask, 255, 0).astype(np.uint8)

    Image.fromarray(np.dstack([lip_rgb, lip_a]), mode="RGBA").save(OUT_DIR / "gate_fissure_front_lip.png")
    Image.fromarray(compute_normal_map(lip_h, lip_a, strength=3.0), mode="RGB").save(OUT_DIR / "gate_fissure_front_lip_normal.png")
    print("Built dual-layer 32-bit ground fissures")


def build_contact_preview(built_gates):
    CW, CH = 360, 310
    sheet = Image.new("RGBA", (CW * 3, CH * 3), (12, 10, 20, 255))

    road = Image.open(CEMETERY_DIR / "road_25d_tile.png").convert("RGBA")
    fence = Image.open(CEMETERY_DIR / "iron_fence_tile.png").convert("RGBA")
    fissure_b = Image.open(OUT_DIR / "gate_fissure_back.png").convert("RGBA")
    fissure_f = Image.open(OUT_DIR / "gate_fissure_front_lip.png").convert("RGBA")

    order = ["combat", "bloodtide", "event", "campfire", "shop", "treasure", "oracle", "elite", "boss"]
    for idx, kind in enumerate(order):
        gx = (idx % 3) * CW
        gy = (idx // 3) * CH
        cell = Image.new("RGBA", (CW, CH), (16, 12, 26, 255))

        for tx in range(0, CW, fence.width * 2):
            cell.alpha_composite(fence.resize((fence.width * 2, fence.height * 2), Image.Resampling.NEAREST), (tx, 162))
        road_2x = road.crop((0, 0, 180, 60)).resize((360, 120), Image.Resampling.NEAREST)
        cell.alpha_composite(road_2x, (0, 234))

        gate_img, em_img, pm_u8, app_f1, _ = built_gates[kind]
        cfg = PALETTES[kind]
        gw, gh = gate_img.size
        scale = 2
        sw, sh = gw * scale, gh * scale
        px = (CW - sw) // 2
        py = 252 - sh

        fb2 = fissure_b.resize((fissure_b.width * scale, fissure_b.height * scale), Image.Resampling.NEAREST)
        cell.alpha_composite(fb2, ((CW - fb2.width) // 2, 252 - fb2.height // 2 - 4))

        # 恢复第一版浓郁饱满的发光门洞雾光底色 + 叠上 Q 版浓黑简笔画幻象预览！
        gl_lo = np.array(hex2rgb(cfg["glow_lo"]), dtype=np.float32)
        gl_mid = np.array(hex2rgb(cfg["glow_mid"]), dtype=np.float32)
        pm_f = pm_u8.astype(np.float32) / 255.0
        py_g, px_g = np.mgrid[0:gh, 0:gw].astype(np.float32)
        radial = np.clip(1.0 - np.hypot((px_g - gw * 0.5) / (gw * 0.26), (py_g - gh * 0.62) / (gh * 0.36)), 0.0, 1.0)
        p_rgba = np.zeros((gh, gw, 4), dtype=np.uint8)
        p_col = gl_lo * (1.0 - radial[:, :, None] * 0.78) + gl_mid * (radial[:, :, None] * 0.78)
        p_rgba[:, :, :3] = np.clip(p_col * 0.85, 0, 255).astype(np.uint8)
        p_rgba[:, :, 3] = (pm_f * 245).astype(np.uint8)
        p_img = Image.fromarray(p_rgba, mode="RGBA").resize((sw, sh), Image.Resampling.NEAREST)
        cell.alpha_composite(p_img, (px, py))
        cell.alpha_composite(app_f1.resize((sw, sh), Image.Resampling.NEAREST), (px, py))

        cell.alpha_composite(gate_img.resize((sw, sh), Image.Resampling.NEAREST), (px, py))
        cell.alpha_composite(em_img.resize((sw, sh), Image.Resampling.NEAREST), (px, py))

        ff2 = fissure_f.resize((fissure_f.width * scale, fissure_f.height * scale), Image.Resampling.NEAREST)
        cell.alpha_composite(ff2, ((CW - ff2.width) // 2, 252 - ff2.height // 2 - 2))

        sheet.paste(cell, (gx, gy))

    out = SCRATCH_DIR / "gothic_gates_preview.png"
    sheet.convert("RGB").save(out)
    print(f"Saved v2 9-gate preview sheet -> {out}")


if __name__ == "__main__":
    built = {}
    for k, v in PALETTES.items():
        built[k] = build_single_gate(k, v)
    build_dual_layer_ground_fissure()
    build_contact_preview(built)
