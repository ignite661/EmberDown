"""
EmberDown 统一 32-bit 暗黑哥特怪物美术与特效工坊内核 (enemy_art_lib.py)
目标：保证全游戏所有自制怪物与 CreativeKind (灰烬死灵 / 血月狂战魔) 及主角 Ash、熔炉屠夫
处于 100% 同一套主色板、像素密度、硬边 Smear 刀光与余烬化灰消散视觉水准。
"""

from __future__ import annotations

import json
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
MOCAP_RUN_JSON = ROOT / "Tools" / "raw_cache" / "mixamo_rifle_run_pose2d.json"

# =============================================================================
# 1. EmberDown Act I 唯一锁定的《血月哥特主色板》
#    严格对齐 Ash v3.1 / 灰烬死灵 / 血月狂战魔 / 熔炉屠夫 的真实色阶
# =============================================================================
OUTLINE = (12, 9, 18, 255)

# 冷锻铁黑曜甲（5 阶，高对比确保在 Style B1 深蓝玄武石板上如浮雕般立体）
IRON_VOID = (20, 18, 30, 255)
IRON_DARK = (38, 36, 52, 255)
IRON_MID  = (68, 66, 88, 255)
IRON_HIGH = (108, 108, 134, 255)
IRON_SPEC = (158, 162, 186, 255)

# 苍白古骨（4 阶，用于颌骨、肋骨、裸露臂骨与骸骨细节）
BONE_DARK = (92, 84, 96, 255)
BONE_MID  = (156, 148, 148, 255)
BONE_HIGH = (212, 204, 192, 255)
BONE_SPEC = (242, 236, 222, 255)

# 残破暗血红披风 / 战袍（4 阶）
CLOTH_VOID = (48, 13, 22, 255)
CLOTH_DARK = (92, 18, 28, 255)
CLOTH_MID  = (148, 28, 38, 255)
CLOTH_HIGH = (198, 48, 48, 255)

# 血月猩红 / 炽金白热余烬光效（5 阶，100% 对齐 NightBorne 刀光与核爆色系）
EMBER_DEEP   = (134, 18, 30, 255)
EMBER_RED    = (224, 46, 46, 255)
EMBER_ORANGE = (255, 134, 42, 255)
EMBER_GOLD   = (255, 218, 120, 255)
EMBER_WHITE  = (255, 248, 222, 255)

# 纯白受击闪影 / 焦炭灰烟
FLASH_WHITE = (255, 248, 226, 255)
ASH_DARK    = (42, 36, 48, 255)
ASH_MID     = (78, 70, 86, 255)


# =============================================================================
# 2. 基础几何、立体阴影像素绘制与 1px 实体轮廓
# =============================================================================
def sample_bezier(ctrl_pts: list[tuple[float, float]], steps: int = 20) -> list[tuple[float, float]]:
    out = []
    for s in range(steps + 1):
        t = s / float(steps)
        pts = list(ctrl_pts)
        while len(pts) > 1:
            pts = [
                (pts[i][0] * (1.0 - t) + pts[i + 1][0] * t,
                 pts[i][1] * (1.0 - t) + pts[i + 1][1] * t)
                for i in range(len(pts) - 1)
            ]
        out.append(pts[0])
    return out


def add_solid_outline(img: Image.Image, outline_col=OUTLINE, skip_bright_glow: bool = True) -> Image.Image:
    """为实体暗黑甲胄与织物补上锐利 1px 黑曜外描边，同时保留高亮余烬/刀光通透感。"""
    arr = np.array(img.convert("RGBA"))
    a = arr[:, :, 3] > 160
    r = arr[:, :, 0].astype(np.int32)
    g = arr[:, :, 1].astype(np.int32)
    b = arr[:, :, 2].astype(np.int32)

    if skip_bright_glow:
        is_glow = ((r > 200) & (g > 115)) | ((r > 215) & (r - b > 125)) | ((r > 235) & (g > 235) & (b > 205))
        solid = a & (~is_glow)
    else:
        solid = a

    dil = solid.copy()
    dil[1:, :] |= solid[:-1, :]
    dil[:-1, :] |= solid[1:, :]
    dil[:, 1:] |= solid[:, :-1]
    dil[:, :-1] |= solid[:, 1:]

    out = arr.copy()
    edge = dil & (arr[:, :, 3] <= 30)
    out[edge] = outline_col
    return Image.fromarray(out, "RGBA")


def draw_shaded_capsule(
    canvas: Image.Image,
    p0: tuple[float, float],
    p1: tuple[float, float],
    r0: float,
    r1: float,
    col_dark: tuple[int, int, int, int],
    col_mid: tuple[int, int, int, int],
    col_high: tuple[int, int, int, int],
    light_dir: tuple[float, float] = (-0.55, -0.83),
    outline: bool = True,
):
    """
    绘制带 3 阶方向受光面与可选内轮廓的硬像素 32-bit 立体胶囊（用于铁甲四肢、骨节、剑柄）。
    相比扁平直线/纯色胶囊，它在每个像素上按柱面法线自动划分暗面/中调/冷铁亮脊！
    """
    w, h = canvas.size
    min_x = max(0, int(math.floor(min(p0[0] - r0, p1[0] - r1) - 2)))
    max_x = min(w - 1, int(math.ceil(max(p0[0] + r0, p1[0] + r1) + 2)))
    min_y = max(0, int(math.floor(min(p0[1] - r0, p1[1] - r1) - 2)))
    max_y = min(h - 1, int(math.ceil(max(p0[1] + r0, p1[1] + r1) + 2)))
    if min_x > max_x or min_y > max_y:
        return

    vx, vy = p1[0] - p0[0], p1[1] - p0[1]
    seg_len2 = max(1e-5, vx * vx + vy * vy)
    lx, ly = light_dir

    px = canvas.load()
    for y in range(min_y, max_y + 1):
        for x in range(min_x, max_x + 1):
            wx, wy = x - p0[0], y - p0[1]
            t = max(0.0, min(1.0, (wx * vx + wy * vy) / seg_len2))
            cx = p0[0] + vx * t
            cy = p0[1] + vy * t
            dx, dy = x - cx, y - cy
            rad = r0 + (r1 - r0) * t
            dist = math.hypot(dx, dy)
            if dist <= rad + (0.75 if outline else 0.0):
                if outline and dist > rad - 0.15:
                    if px[x, y][3] < 200:
                        px[x, y] = OUTLINE
                elif dist <= rad:
                    nx = dx / max(0.25, rad)
                    ny = dy / max(0.25, rad)
                    ndotl = nx * lx + ny * ly
                    if ndotl > 0.34:
                        px[x, y] = col_high
                    elif ndotl > -0.22:
                        px[x, y] = col_mid
                    else:
                        px[x, y] = col_dark


def draw_shaded_poly(
    canvas: Image.Image,
    pts: list[tuple[float, float]],
    col_dark: tuple[int, int, int, int],
    col_mid: tuple[int, int, int, int],
    col_high: tuple[int, int, int, int],
    col_spec: tuple[int, int, int, int] | None = None,
    light_dir: tuple[float, float] = (-0.55, -0.83),
    outline: bool = True,
):
    """绘制硬边 32-bit 立体多边形（用于尖盔、胸甲、肩甲、护胫、宽刃剑身），自动沿受光边缘生成金属亮脊！"""
    w, h = canvas.size
    mask_im = Image.new("L", (w, h), 0)
    md = ImageDraw.Draw(mask_im)
    md.polygon([(round(x), round(y)) for x, y in pts], fill=255)
    m = np.array(mask_im) > 128
    ys, xs = np.where(m)
    if len(xs) == 0:
        return

    cx = float(xs.mean())
    cy = float(ys.mean())
    rx = max(2.0, float(xs.max() - xs.min()) * 0.5)
    ry = max(2.0, float(ys.max() - ys.min()) * 0.5)
    lx, ly = light_dir

    # 计算内部边缘（用于受光面硬高光带）
    eroded = m.copy()
    eroded[1:, :] &= m[:-1, :]
    eroded[:-1, :] &= m[1:, :]
    eroded[:, 1:] &= m[:, :-1]
    eroded[:, :-1] &= m[:, 1:]
    inner_edge = m & (~eroded)

    arr = np.array(canvas)
    nx = (xs - cx) / rx
    ny = (ys - cy) / ry
    ndotl = nx * lx + ny * ly

    for k in range(len(xs)):
        x, y = int(xs[k]), int(ys[k])
        val = ndotl[k]
        if col_spec is not None and inner_edge[y, x] and val > 0.52:
            arr[y, x] = col_spec
        elif val > 0.24 or (inner_edge[y, x] and val > 0.05):
            arr[y, x] = col_high
        elif val > -0.28:
            arr[y, x] = col_mid
        else:
            arr[y, x] = col_dark

    if outline:
        dil = m.copy()
        dil[1:, :] |= m[:-1, :]
        dil[:-1, :] |= m[1:, :]
        dil[:, 1:] |= m[:, :-1]
        dil[:, :-1] |= m[:, 1:]
        edge = dil & (~m)
        arr[edge] = OUTLINE

    canvas.paste(Image.fromarray(arr, "RGBA"))


def draw_pixel_sword(
    canvas: Image.Image,
    grip: tuple[float, float],
    angle_deg: float,
    blade_len: float = 28.0,
    blade_w: float = 4.2,
    pommel_len: float = 6.5,
    ember_charge: float = 0.0,
    notched: bool = True,
):
    """
    绘制 32-bit 残破缺口双手长铁阔剑（支持蓄力时剑锋余烬猩红/炽金充能发光！）。
    angle_deg = 0 指向右，-90 指向正上，+90 指向正下。
    """
    rad = math.radians(angle_deg)
    ux, uy = math.cos(rad), math.sin(rad)
    nx, ny = -uy, ux

    # 剑柄与球首
    pommel = (grip[0] - ux * pommel_len, grip[1] - uy * pommel_len)
    guard = (grip[0] + ux * 2.5, grip[1] + uy * 2.5)
    draw_shaded_capsule(canvas, pommel, guard, 1.3, 1.3, IRON_VOID, IRON_DARK, IRON_MID, outline=True)

    # 十字护手（宽铁护格）
    g_l = (guard[0] + nx * 4.5, guard[1] + ny * 4.5)
    g_r = (guard[0] - nx * 4.5, guard[1] - ny * 4.5)
    draw_shaded_capsule(canvas, g_l, g_r, 1.25, 1.25, IRON_VOID, IRON_MID, IRON_HIGH, outline=True)

    # 剑刃多边形（前窄尖收，带缺口战损质感）
    w0 = blade_w * 0.52
    w1 = blade_w * 0.44
    p_base = (guard[0] + ux * 1.2, guard[1] + uy * 1.2)
    p_mid = (guard[0] + ux * (blade_len * 0.74), guard[1] + uy * (blade_len * 0.74))
    p_tip = (guard[0] + ux * blade_len, guard[1] + uy * blade_len)

    blade_pts = [
        (p_base[0] + nx * w0, p_base[1] + ny * w0),
        (p_mid[0] + nx * w1, p_mid[1] + ny * w1),
        p_tip,
        (p_mid[0] - nx * w1, p_mid[1] - ny * w1),
        (p_base[0] - nx * w0, p_base[1] - ny * w0),
    ]

    if ember_charge > 0.65:
        c_d, c_m, c_h, c_s = EMBER_DEEP, EMBER_RED, EMBER_ORANGE, EMBER_WHITE
    elif ember_charge > 0.25:
        c_d, c_m, c_h, c_s = IRON_DARK, EMBER_DEEP, EMBER_RED, EMBER_GOLD
    else:
        c_d, c_m, c_h, c_s = IRON_DARK, IRON_MID, IRON_HIGH, IRON_SPEC

    draw_shaded_poly(canvas, blade_pts, c_d, c_m, c_h, c_s, light_dir=(-0.45, -0.89), outline=True)

    # 剑脊血槽 / 蓄力灼热火脉
    d = ImageDraw.Draw(canvas)
    fuller_start = (guard[0] + ux * 3.5, guard[1] + uy * 3.5)
    fuller_end = (guard[0] + ux * (blade_len * 0.68), guard[1] + uy * (blade_len * 0.68))
    if ember_charge > 0.15:
        core_col = EMBER_GOLD if ember_charge > 0.6 else EMBER_RED
        d.line([fuller_start, fuller_end], fill=core_col, width=1)
    else:
        d.line([fuller_start, fuller_end], fill=IRON_VOID, width=1)

    # 战损小缺口（增加暗黑苍凉兵刃辨识度）
    if notched:
        nk = (guard[0] + ux * (blade_len * 0.54) + nx * (w1 * 0.92),
              guard[1] + uy * (blade_len * 0.54) + ny * (w1 * 0.92))
        ix, iy = int(round(nk[0])), int(round(nk[1]))
        if 1 <= ix < canvas.width - 1 and 1 <= iy < canvas.height - 1:
            canvas.putpixel((ix, iy), OUTLINE)


def draw_tattered_cloak(
    canvas: Image.Image,
    shoulder: tuple[float, float],
    back_reach: float,
    drop: float,
    phase: float,
    wave_amp: float = 2.6,
    swing_x: float = 0.0,
):
    """绘制残破暗血红披风（带行波飘动与下摆裂齿，和 Ash 红围巾及熔炉屠夫红披风 100% 同源）。"""
    sx, sy = shoulder
    # 顶缘主弧
    top_ctrl = [
        (sx, sy),
        (sx - back_reach * 0.38 + swing_x * 0.35, sy + drop * 0.18 + math.sin(phase) * wave_amp * 0.45),
        (sx - back_reach * 0.74 + swing_x * 0.72, sy + drop * 0.46 + math.sin(phase - 1.2) * wave_amp * 0.85),
        (sx - back_reach + swing_x, sy + drop * 0.82 + math.sin(phase - 2.3) * wave_amp),
    ]
    # 内底缘（更垂坠）
    bot_ctrl = [
        (sx - 2.0, sy + 5.0),
        (sx - back_reach * 0.28 + swing_x * 0.25, sy + drop * 0.55 + math.sin(phase - 0.5) * wave_amp * 0.35),
        (sx - back_reach * 0.58 + swing_x * 0.55, sy + drop * 0.95 + math.sin(phase - 1.5) * wave_amp * 0.7),
        (sx - back_reach * 0.82 + swing_x * 0.85, sy + drop * 1.06 + math.sin(phase - 2.6) * wave_amp * 0.95),
    ]
    top_pts = sample_bezier(top_ctrl, 14)
    bot_pts = sample_bezier(bot_ctrl, 14)

    # 尾端加 2 道残破锯齿裂口
    t_end = top_pts[-1]
    b_end = bot_pts[-1]
    mid_tip = ((t_end[0] + b_end[0]) * 0.5 + 3.2, (t_end[1] + b_end[1]) * 0.5 - 1.2)
    poly = top_pts + [mid_tip] + list(reversed(bot_pts))

    draw_shaded_poly(canvas, poly, CLOTH_VOID, CLOTH_DARK, CLOTH_MID, CLOTH_HIGH, light_dir=(-0.25, -0.96), outline=True)

    # 顶肩折痕亮红点睛
    d = ImageDraw.Draw(canvas)
    for i in range(min(8, len(top_pts) - 1)):
        p_a = (top_pts[i][0], top_pts[i][1] + 1.0)
        p_b = (top_pts[i + 1][0], top_pts[i + 1][1] + 1.0)
        d.line([p_a, p_b], fill=CLOTH_HIGH if i < 4 else CLOTH_MID, width=1)


# =============================================================================
# 3. 巨幅硬边像素 Smear 弧形刀光引擎（对标 NightBorne F9 爆发张力！）
# =============================================================================
def draw_crescent_smear(
    w: int,
    h: int,
    center: tuple[float, float],
    rx: float,
    ry: float,
    start_deg: float,
    end_deg: float,
    max_thickness: float,
    peak_t: float = 0.78,
    fade_level: float = 1.0,
    seed: int = 7,
) -> Image.Image:
    """
    生成极度干脆锐利的硬边像素新月 Smear 刀光层（白金极亮刃芯 + 炽金过渡 + 血月猩红外焰 + 飞溅火星）。
    - start_deg -> end_deg 按顺时针扫掠（0°=右, -90°=正上, +90°=正下）
    - peak_t 控制最宽厚点（一般 0.75~0.88 靠近刀锋落点，拉出极强高速劈砍甩尾感！）
    - fade_level=1.0 为主爆发帧，0.45~0.65 为残焰余弧帧
    """
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    cx, cy = center
    rng = np.random.default_rng(seed)

    # 沿弧线密集采样内外轮廓点，逐像素硬边栅格化（杜绝模糊抗锯齿！）
    steps = 120
    a0 = math.radians(start_deg)
    a1 = math.radians(end_deg)

    def paint_band(thick_scale: float, inner_bias: float, color: tuple[int, int, int, int], t_min: float = 0.0):
        outer_pts = []
        inner_pts = []
        for s in range(steps + 1):
            u = s / float(steps)
            if u < t_min:
                continue
            uu = (u - t_min) / max(1e-4, 1.0 - t_min)
            ang = a0 + (a1 - a0) * u
            # 尾部尖细、刀头厚重饱胀、收口干脆利落
            if uu < peak_t:
                prof = math.sin((uu / max(1e-4, peak_t)) * math.pi * 0.5) ** 1.25
            else:
                prof = math.cos(((uu - peak_t) / max(1e-4, 1.0 - peak_t)) * math.pi * 0.5) ** 0.55

            th = max(0.8, max_thickness * prof * thick_scale)
            ox = cx + math.cos(ang) * (rx + th * (1.0 - inner_bias))
            oy = cy + math.sin(ang) * (ry + th * (1.0 - inner_bias))
            ix = cx + math.cos(ang) * max(2.0, rx - th * inner_bias)
            iy = cy + math.sin(ang) * max(2.0, ry - th * inner_bias)
            outer_pts.append((ox, oy))
            inner_pts.append((ix, iy))

        if len(outer_pts) < 3:
            return
        poly = outer_pts + list(reversed(inner_pts))
        mask = Image.new("L", (w, h), 0)
        ImageDraw.Draw(mask).polygon([(round(x), round(y)) for x, y in poly], fill=255)
        m = np.array(mask) > 128
        arr[m] = color

    if fade_level >= 0.85:
        # 主爆发帧：最外暗血红余焰 -> 炽红 -> 熔金橙 -> 耀眼白金弧芯！
        paint_band(1.24, 0.45, EMBER_DEEP, t_min=0.0)
        paint_band(1.06, 0.48, EMBER_RED, t_min=0.05)
        paint_band(0.84, 0.50, EMBER_ORANGE, t_min=0.14)
        paint_band(0.62, 0.52, EMBER_GOLD, t_min=0.22)
        paint_band(0.42, 0.54, EMBER_WHITE, t_min=0.30)
    else:
        # 余焰收尾帧：窄长断裂猩红/炽金残影
        paint_band(0.85 * fade_level, 0.42, EMBER_DEEP, t_min=0.18)
        paint_band(0.62 * fade_level, 0.46, EMBER_RED, t_min=0.28)
        paint_band(0.36 * fade_level, 0.50, EMBER_ORANGE, t_min=0.40)

    # 弧线外沿迸溅硬像素火星
    n_sparks = 14 if fade_level >= 0.85 else 7
    for k in range(n_sparks):
        u = float(rng.uniform(0.28, 0.98))
        ang = a0 + (a1 - a0) * u
        dist_j = float(rng.uniform(1.5, 6.5))
        sx = int(round(cx + math.cos(ang) * (rx + max_thickness * 0.55 + dist_j)))
        sy = int(round(cy + math.sin(ang) * (ry + max_thickness * 0.55 + dist_j)))
        col = EMBER_WHITE if (fade_level >= 0.85 and k % 3 == 0) else (EMBER_GOLD if k % 2 == 0 else EMBER_RED)
        if 1 <= sx < w - 1 and 1 <= sy < h - 1:
            arr[sy, sx] = col
            if k % 3 == 0 and sx + 1 < w - 1:
                arr[sy, sx + 1] = EMBER_ORANGE

    return Image.fromarray(arr, "RGBA")


# =============================================================================
# 4. 像素级「甲骨裂红 + 余烬化灰上浮消散」死亡特效引擎（对标死灵法师！）
# =============================================================================
def make_ash_dissolve_frames(
    pose_frames: list[Image.Image],
    n_dissolve_frames: int = 9,
    seed: int = 107,
) -> list[Image.Image]:
    """
    输入 3 帧崩解前置姿态 pose_frames[0..2]（后仰 -> 裂甲白闪 -> 俯塌跪落），
    自动接续 n_dissolve_frames 帧高精度像素溶解化灰动画：
    - 基于平滑空间噪点 + 自下而上/边缘向内消融梯度，逐帧剥离固体像素；
    - 刚被剥离的像素边缘瞬间点燃为 白金/炽橙/血红 余烬光点，并向上飘升伴随微风横摆，随后冷却为暗炭灰消散！
    """
    w, h = pose_frames[-1].size
    rng = np.random.default_rng(seed)

    # 1. 前置崩解帧：给第 1 帧加耀眼受击白闪，给第 2 帧在胸甲/躯干割出炽红裂隙
    out_frames: list[Image.Image] = []
    for idx, pf in enumerate(pose_frames):
        arr = np.array(pf.convert("RGBA"))
        a = arr[:, :, 3] > 128
        if idx == 1:
            # 死亡致命一击瞬间闪白（跟 NightBorne/Necromancer 同款凌厉白闪）
            arr[a] = FLASH_WHITE
        elif idx == 2:
            # 有机锯齿裂隙（集中在躯干与盔甲内部，拒绝机械直线大叉）
            ys, xs = np.where(a)
            if len(xs) > 0:
                y0, y1 = float(ys.min()), float(ys.max())
                cy_mid = y0 + (y1 - y0) * 0.42
                cx_mid = float(xs.mean())
                for k in range(len(xs)):
                    x, y = int(xs[k]), int(ys[k])
                    if abs(y - cy_mid) > (y1 - y0) * 0.34 or abs(x - cx_mid) > 12:
                        continue
                    jag1 = math.sin(y * 0.65) * 1.9
                    jag2 = math.cos(x * 0.55) * 1.6
                    d1 = abs((x - cx_mid - jag1) * 0.85 + (y - cy_mid) * 0.42)
                    d2 = abs((x - cx_mid) * 0.38 - (y - cy_mid - jag2) * 0.92)
                    if d1 < 0.95 or (d2 < 0.85 and rng.random() < 0.65):
                        arr[y, x] = EMBER_WHITE if rng.random() < 0.25 else (EMBER_GOLD if rng.random() < 0.55 else EMBER_RED)
        out_frames.append(Image.fromarray(arr, "RGBA"))

    # 2. 构造最后定格躯体的像素溶解阈值场（0..1，越早消融的值越小）
    base = np.array(pose_frames[-1].convert("RGBA"))
    solid = base[:, :, 3] > 128
    ys, xs = np.where(solid)
    if len(xs) == 0:
        return out_frames

    y_min, y_max = float(ys.min()), float(ys.max())
    x_min, x_max = float(xs.min()), float(xs.max())
    cx = (x_min + x_max) * 0.5

    # 平滑低频块状噪点 + 细粒噪点混合，模拟有机碎裂剥落而不是随机电视雪花
    coarse = rng.random((h // 3 + 2, w // 3 + 2))
    noise = np.zeros((h, w), dtype=np.float32)
    for y in range(h):
        for x in range(w):
            noise[y, x] = 0.58 * coarse[y // 3, x // 3] + 0.42 * rng.random()

    # 边缘与下方优先开始灼烧消散，核心胸腔与头盔稍晚 2 帧瓦解
    yy, xx = np.mgrid[0:h, 0:w]
    y_norm = np.clip((y_max - yy) / max(1.0, y_max - y_min), 0.0, 1.0)  # 脚底=0 先融，头顶=1 稍晚
    edge_dist = np.abs(xx - cx) / max(1.0, (x_max - x_min) * 0.5)
    dissolve_field = np.clip(0.45 * y_norm + 0.45 * noise + 0.10 * (1.0 - np.clip(edge_dist, 0.0, 1.0)), 0.0, 1.0)

    # 活跃余烬微粒列表：[x, y, vx, vy, age, max_age, is_bright]
    particles: list[list[float]] = []

    for step in range(n_dissolve_frames):
        t = (step + 1) / float(n_dissolve_frames)
        # 末两帧彻底清零主体，只剩飘散的余烬火星
        thresh = 1.05 if step >= n_dissolve_frames - 2 else (t * 1.06)
        prev_thresh = (step / float(n_dissolve_frames)) * 1.06

        frame_arr = np.zeros((h, w, 4), dtype=np.uint8)

        # 仍存活的实体像素：靠近日益逼近的消融线时点燃成炽红/炽金焦边
        alive = solid & (dissolve_field >= thresh)
        burn_edge = alive & (dissolve_field < thresh + 0.13)
        body_keep = alive & (~burn_edge)

        # 实体微降明度变成焦炭暗铁
        frame_arr[body_keep] = base[body_keep]
        if step >= 1:
            dark_fac = max(0.42, 1.0 - step * 0.09)
            frame_arr[body_keep, 0] = (frame_arr[body_keep, 0] * dark_fac).astype(np.uint8)
            frame_arr[body_keep, 1] = (frame_arr[body_keep, 1] * dark_fac).astype(np.uint8)
            frame_arr[body_keep, 2] = (frame_arr[body_keep, 2] * dark_fac).astype(np.uint8)

        # 炽热燃烧边缘
        by, bx = np.where(burn_edge)
        for k in range(len(bx)):
            x, y = int(bx[k]), int(by[k])
            dist_to_front = dissolve_field[y, x] - thresh
            if dist_to_front < 0.045:
                frame_arr[y, x] = EMBER_GOLD if rng.random() < 0.45 else EMBER_ORANGE
            else:
                frame_arr[y, x] = EMBER_RED if rng.random() < 0.70 else EMBER_DEEP

        # 刚刚在本帧剥离溶解的像素 -> 抽样转化为向上飘散的余烬火星与灰烬粒！
        just_gone = solid & (dissolve_field < thresh) & (dissolve_field >= prev_thresh)
        jy, jx = np.where(just_gone)
        for k in range(len(jx)):
            if rng.random() < 0.24:
                px_x = float(jx[k])
                px_y = float(jy[k])
                vx = float(rng.uniform(-1.3, 1.6))
                vy = float(rng.uniform(-3.6, -1.4))
                max_age = float(rng.integers(3, 6))
                bright = 1.0 if rng.random() < 0.55 else 0.0
                particles.append([px_x, px_y, vx, vy, 0.0, max_age, bright])

        # 更新并绘制所有余烬粒子（炽金 -> 猩红 -> 暗灰消散）
        next_particles = []
        for p in particles:
            p[0] += p[2] + math.sin(step * 1.1 + p[1] * 0.2) * 0.45
            p[1] += p[3]
            p[3] *= 0.90  # 轻微空气阻力缓升
            p[4] += 1.0
            if p[4] < p[5]:
                ix, iy = int(round(p[0])), int(round(p[1]))
                if 0 <= ix < w and 0 <= iy < h:
                    life_ratio = p[4] / p[5]
                    if life_ratio < 0.30 and p[6] > 0.5:
                        col = EMBER_GOLD
                    elif life_ratio < 0.58:
                        col = EMBER_RED if p[6] > 0.5 else EMBER_ORANGE
                    elif life_ratio < 0.82:
                        col = EMBER_DEEP if p[6] > 0.5 else ASH_MID
                    else:
                        col = ASH_DARK
                    frame_arr[iy, ix] = col
                next_particles.append(p)
        particles = next_particles

        out_frames.append(Image.fromarray(frame_arr, "RGBA"))

    return out_frames


# =============================================================================
# 5. 受击 5 帧通用生成器（复刻 Necromancer / NightBorne 利落闪白受击感）
# =============================================================================
def apply_hurt_flash(img: Image.Image, mode: str = "white") -> Image.Image:
    arr = np.array(img.convert("RGBA"))
    a = arr[:, :, 3] > 128
    if mode == "white":
        arr[a] = FLASH_WHITE
    elif mode == "crimson":
        arr[a, 0] = np.clip(arr[a, 0].astype(np.int32) + 120, 0, 255).astype(np.uint8)
        arr[a, 1] = (arr[a, 1].astype(np.int32) * 0.45).astype(np.uint8)
        arr[a, 2] = (arr[a, 2].astype(np.int32) * 0.45).astype(np.uint8)
    return Image.fromarray(arr, "RGBA")


# =============================================================================
# 6. Mixamo 2D 动捕骨骼步态采样器（直接给任意人形怪赋予真实人类步频与重心起伏！）
# =============================================================================
def load_mixamo_walk_angles(num_frames: int = 8) -> list[dict]:
    """
    从本地 mixamo_rifle_run_pose2d.json 提取 8 帧真实人类步态腿角与髋部高低起伏，
    并按重甲步兵步幅柔化（不像冲刺那样极端俯冲，而是沉稳霸气的阔步前压！）。
    """
    if MOCAP_RUN_JSON.exists():
        data = json.loads(MOCAP_RUN_JSON.read_text(encoding="utf-8"))
        raw_frames = data.get("frames", [])
        if len(raw_frames) >= num_frames:
            out = []
            # 找到最低脚底用于归一化髋部起伏
            hips_ys = [f["joints_2d"]["Hips"][1] for f in raw_frames[:num_frames]]
            hip_base = sum(hips_ys) / len(hips_ys)
            for i in range(num_frames):
                f = raw_frames[i]
                # 将奔跑大腿/小腿角度柔化为重装剑士 72% 幅度的沉稳大跨步（零小碎步、也不过分前趴）
                l_th = f["left_leg"]["thigh_deg"] * 0.72
                l_sh = f["left_leg"]["shin_deg"] * 0.68
                r_th = f["right_leg"]["thigh_deg"] * 0.72
                r_sh = f["right_leg"]["shin_deg"] * 0.68
                hip_bob = (f["joints_2d"]["Hips"][1] - hip_base) * 0.65
                lean = max(8.0, min(18.0, f.get("torso_lean_deg", 16.0) * 0.52))
                out.append({
                    "l_thigh": l_th,
                    "l_shin": l_sh,
                    "r_thigh": r_th,
                    "r_shin": r_sh,
                    "hip_bob": hip_bob,
                    "lean_deg": lean,
                    "front_is_left": f.get("front_side", "Left") == "Left",
                })
            return out

    # 纯数学兜底步态（确保无 JSON 时仍可运行）
    out = []
    for i in range(num_frames):
        ph = (i / float(num_frames)) * math.tau
        out.append({
            "l_thigh": math.sin(ph) * 28.0,
            "l_shin": min(0.0, -math.cos(ph) * 32.0 - 8.0),
            "r_thigh": math.sin(ph + math.pi) * 28.0,
            "r_shin": min(0.0, -math.cos(ph + math.pi) * 32.0 - 8.0),
            "hip_bob": -abs(math.sin(ph)) * 2.2,
            "lean_deg": 13.0,
            "front_is_left": math.sin(ph) >= 0,
        })
    return out
