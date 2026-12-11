"""
EmberDown 自机「灰烬 (Ash)」32-bit 顶级 2D 像素动画工坊 v3：
- 100% 保留原画定妆照 (raw_hero_idle_qwen.png) 的顶级暗黑余烬 32-bit 颜值（兜帽、琥珀护目镜、金属肩甲、战术胸甲、金属护膝、系带军靴）
- 彻底根治「跑步小碎步」与「挥刀像小鸭子划水」两大僵硬根因：
  1. hero_body_run8.png       : 直接由 Mixamo Rifle Run.fbx 真人动捕 2D 骨骼驱动！24° 特种兵战术前倾 + 38px 霸气跨步 + 后脚蹬直 + 折叠高勾 + 陀螺仪稳头！
  2. hero_body_run_start2.png : 2 帧起步低姿爆发（压低蓄力 -> 爆蹬跨步无缝进 Run8）
  3. hero_body_run_stop3.png  : 3 帧急停刹车滑步（前靴狠刹 + 后仰抵消惯性 + 红围巾/风衣向前甩过肩头回荡！）
  4. hero_slash_combo1_6f.png : 6 帧全身正手斜下重斩（F0 扭腰蓄势 + F1 跨步爆发+巨幅冷白/炽焰像素 Smear 涂抹弧光 + F2 斩透贯通 + F3~F5 独立可取消收刀！）
  5. hero_slash_combo2_6f.png : 6 帧全身反手上撩连斩（低姿蓄力 -> 逆月牙冲天 Smear 上撩 -> 高位旋刀归鞘，与 Combo1 交替连段！）
  6. hero_body_idle8.png      : 8 帧战术低戒备柔和呼吸待机 + 护目镜琥珀扫描流光 + 细腻双飘带行波
  7. hero_body_hurt2.png      : 2 帧受击后仰硬直
  8. 同步导出多图层 .aseprite 工程、4x 检视接触表、以及共享全局调色板零失真 4x 预览 GIF（含实机持枪合成预览）！
"""

import json
import math
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
TOOLS_DIR = ROOT / "Tools"
sys.path.insert(0, str(TOOLS_DIR))
import build_hero_v2 as v2
import build_hero_arms as arms

RAW_IDLE = ROOT / "Tools" / "raw_cache" / "raw_hero_idle_qwen.png"
MOCAP_JSON = ROOT / "Tools" / "raw_cache" / "mixamo_rifle_run_pose2d.json"
OUT_RIG = ROOT / "Assets" / "Sprites" / "Player" / "Rig"
OUT_SHOWCASE = ROOT / "Assets" / "Sprites" / "Player" / "Showcase"
OUT_PREVIEW = ROOT / "Tools" / "raw_cache" / "hero_v3_preview"
LAYERS_TMP = ROOT / "Tools" / "raw_cache" / "hero_v3_layers"
ASEPRITE_EXE = r"D:\Pixel\Aseprite\Aseprite\aseprite.exe"
PACK_LUA = ROOT / "Tools" / "pack_multilayer.lua"

W, H = 96, 96
GROUND_Y = 90.0

# 严格对齐的暗黑余烬 32-bit 调色板
COL_OUTLINE = (16, 13, 22, 255)
COL_SCARF_DARK = (96, 23, 28, 255)
COL_SCARF_MID = (158, 34, 38, 255)
COL_SCARF_LIGHT = (206, 56, 44, 255)
COL_EMBER_ORANGE = (236, 112, 34, 255)
COL_EMBER_GOLD = (252, 200, 68, 255)

COL_COAT_INNER = (20, 25, 34, 255)
COL_COAT_DARK = (32, 40, 52, 255)
COL_COAT_MID = (48, 60, 74, 255)
COL_COAT_HIGH = (74, 92, 112, 255)

COL_PANT_DARK = (21, 27, 37, 255)
COL_PANT_MID = (32, 42, 56, 255)
COL_PANT_HIGH = (49, 62, 82, 255)
COL_STRAP = (18, 17, 22, 255)

COL_SLEEVE_DARK = (25, 32, 43, 255)
COL_SLEEVE_MID = (42, 53, 68, 255)
COL_SLEEVE_HIGH = (68, 84, 104, 255)
COL_GLOVE_DARK = (22, 20, 26, 255)
COL_GLOVE_MID = (44, 41, 52, 255)

COL_SMEAR_WHITE = (255, 255, 255, 255)
COL_SMEAR_ICE = (232, 245, 255, 255)
COL_SMEAR_GOLD = (255, 214, 102, 248)
COL_SMEAR_EMBER = (242, 108, 34, 232)
COL_SMEAR_CRIMSON = (168, 36, 44, 200)

COL_DUST_LIGHT = (184, 190, 208, 215)
COL_DUST_MID = (132, 138, 158, 185)
COL_DUST_DARK = (92, 96, 114, 145)


def sample_bezier(ctrl_pts, steps=18):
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


def draw_thick_capsule(draw: ImageDraw.ImageDraw, p0, p1, r0, r1, fill):
    steps = max(10, int(math.hypot(p1[0] - p0[0], p1[1] - p0[1]) * 2.5))
    for i in range(steps + 1):
        t = i / steps
        x = p0[0] + (p1[0] - p0[0]) * t
        y = p0[1] + (p1[1] - p0[1]) * t
        r = r0 + (r1 - r0) * t
        draw.ellipse((x - r, y - r, x + r, y + r), fill=fill)


def draw_dual_scarf_bezier(main_ctrl, sub_ctrl, sparks=None) -> Image.Image:
    """平滑贝塞尔双尾余烬红围巾（支持跑步后拉、急停前甩、挥刀离心甩飞！）。"""
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    def paint(ctrl, base_r, tip_r):
        pts = sample_bezier(ctrl, steps=18)
        n = len(pts) - 1
        # Pass 1: 深红背影
        for i in range(n):
            u0, u1 = i / n, (i + 1) / n
            r0 = base_r * (1.0 - u0) + tip_r * u0
            r1 = base_r * (1.0 - u1) + tip_r * u1
            col = COL_EMBER_ORANGE if u0 > 0.78 else COL_SCARF_DARK
            draw_thick_capsule(d, (pts[i][0], pts[i][1] + 0.6), (pts[i + 1][0], pts[i + 1][1] + 0.6), r0, r1, col)
        # Pass 2: 猩红主体与余烬尾端
        for i in range(n):
            u0, u1 = i / n, (i + 1) / n
            r0 = (base_r * (1.0 - u0) + tip_r * u0) * 0.76
            r1 = (base_r * (1.0 - u1) + tip_r * u1) * 0.76
            if u0 > 0.82:
                col = COL_EMBER_GOLD
            elif u0 > 0.66:
                col = COL_EMBER_ORANGE
            else:
                col = COL_SCARF_MID
            draw_thick_capsule(d, (pts[i][0], pts[i][1] - 0.3), (pts[i + 1][0], pts[i + 1][1] - 0.3), r0, r1, col)
        # Pass 3: 顶缘高光
        for i in range(n):
            u0 = i / n
            r0 = base_r * (1.0 - u0) + tip_r * u0
            if u0 < 0.72:
                d.line([(pts[i][0], pts[i][1] - r0 * 0.45), (pts[i + 1][0], pts[i + 1][1] - r0 * 0.45)], fill=COL_SCARF_LIGHT, width=1)
        # 尾端炽焰分叉
        tx, ty = pts[-1]
        px, py = pts[-2]
        vx, vy = tx - px, ty - py
        vl = max(1e-4, math.hypot(vx, vy))
        ux, uy = vx / vl, vy / vl
        nx, ny = -uy, ux
        d.line([(tx, ty), (tx + ux * 3.5 + nx * 1.4, ty + uy * 3.5 + ny * 1.4)], fill=COL_EMBER_ORANGE, width=1)
        d.line([(tx, ty), (tx + ux * 3.0 - nx * 1.6, ty + uy * 3.0 - ny * 1.6)], fill=COL_EMBER_GOLD, width=1)

    paint(sub_ctrl, 2.2, 1.2)
    paint(main_ctrl, 2.7, 1.3)
    layer = v2.add_pixel_outline(layer, COL_OUTLINE)

    if sparks:
        d2 = ImageDraw.Draw(layer)
        for sx, sy, bright in sparks:
            ix, iy = int(round(sx)), int(round(sy))
            if 1 <= ix < W - 1 and 1 <= iy < H - 1:
                d2.point((ix, iy), fill=COL_EMBER_GOLD if bright else COL_EMBER_ORANGE)
                if bright and ix + 1 < W - 1:
                    d2.point((ix + 1, iy), fill=COL_EMBER_ORANGE)
    return layer


def render_wave_scarf(neck_pos, phase: float, speed_mode: str = "run") -> Image.Image:
    """行波方程驱动的双尾猩红围巾（idle / run / sprint）。"""
    nx, ny = neck_pos
    if speed_mode == "run":
        len1, len2 = 36.0, 28.0
        droop1, droop2 = 3.5, 10.0
        amp1, amp2 = 3.2, 3.8
    else:
        len1, len2 = 28.0, 23.0
        droop1, droop2 = 13.0, 19.5
        amp1, amp2 = 1.6, 2.0

    def build_ctrl(length, droop, amp, p_off, y_off):
        pts = []
        for k in range(4):
            u = k / 3.0
            x = nx - u * length
            wave = math.sin(u * 4.5 - phase - p_off) * amp * (0.2 + 0.9 * u)
            y = ny + y_off + u * droop + wave
            pts.append((x, y))
        return pts

    c1 = build_ctrl(len1, droop1, amp1, 0.0, 0.0)
    c2 = build_ctrl(len2, droop2, amp2, 1.15, 2.5)
    sparks = []
    n_sp = 3 if speed_mode == "run" else 2
    for k in range(n_sp):
        frac = ((phase / (2 * math.pi)) + k * 0.37) % 1.0
        tx, ty = c1[-1] if k % 2 == 0 else c2[-1]
        ex = tx - 2.5 - frac * (14.0 if speed_mode == "run" else 7.5)
        ey = ty - frac * (4.0 if speed_mode == "run" else 10.0) + math.sin(frac * 6.0 + k) * 1.6
        sparks.append((ex, ey, frac < 0.45))
    return draw_dual_scarf_bezier(c1, c2, sparks)


def render_coat_tail_bezier(hip_pos, back_reach: float, drop: float, wave_amp: float, phase: float, forward_kick: float = 0.0) -> Image.Image:
    """弯曲燕尾战术风衣下摆（支持高速水平后扬 & 急停/挥刀甩飞！）。"""
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    hx, hy = hip_pos

    top_edge, bot_edge = [], []
    segs = 10
    for i in range(segs + 1):
        u = i / segs
        w = math.sin(u * 3.6 - phase * 2.0) * wave_amp * (u ** 1.05)
        tx = hx - 2.5 - (u ** 0.92) * back_reach + (u ** 1.4) * forward_kick
        ty = hy - 1.5 + (u ** 1.12) * drop - w
        # 严格防穿地
        ty = min(GROUND_Y - 2.5, ty)
        top_edge.append((tx, ty))
        width_scale = math.sin(u * math.pi * 0.82 + 0.32)
        bx = tx + 5.2 + 4.4 * width_scale
        by = min(GROUND_Y - 1.2, ty + 4.2 + 4.8 * width_scale + 0.55 * w)
        bot_edge.append((bx, by))

    inner_poly = top_edge + [(x + 1.4, min(GROUND_Y - 1.0, y + 1.4)) for x, y in reversed(bot_edge)]
    d.polygon(inner_poly, fill=COL_COAT_INNER)
    d.polygon(top_edge + list(reversed(bot_edge)), fill=COL_COAT_DARK)
    mid_edge = [((t[0] + b[0]) * 0.5, (t[1] + b[1]) * 0.5 - 0.4) for t, b in zip(top_edge, bot_edge)]
    d.polygon(top_edge + list(reversed(mid_edge)), fill=COL_COAT_MID)
    d.line(top_edge, fill=COL_COAT_HIGH, width=1)
    return v2.add_pixel_outline(layer, COL_OUTLINE)


def draw_dust_puffs(puffs) -> Image.Image:
    """绘制接地像素烟尘（落地/起步/刹车滑步）。"""
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for x, y, rw, rh, style in puffs:
        c0 = COL_DUST_DARK if style == "fade" else COL_DUST_MID
        c1 = COL_DUST_MID if style == "fade" else COL_DUST_LIGHT
        d.ellipse((x - rw, y - rh, x + rw, y + rh), fill=c0)
        if rw >= 2 and rh >= 2:
            d.ellipse((x - rw + 1, y - rh + 1, x + rw - 1, y + rh - 1), fill=c1)
    return layer


def render_leg_v3(
    parts,
    hip_pos: tuple[float, float],
    thigh_deg: float,
    knee_bend_deg: float,
    ankle_deg: float,
    scale: float,
    is_back: bool,
    thigh_len: float = 14.8,
    shin_len: float = 13.4,
) -> tuple[Image.Image, float]:
    """
    高张力 2-bone 真实关节奔跑/格斗腿：
    - 返回 (layer, lowest_boot_y) 供每帧自动接地微调，彻底消灭浮空或穿地！
    - thigh_deg: 相对垂直向下(+Y)的前摆角（正值=向前/右抬腿，负值=向后/左蹬腿）
    - knee_bend_deg: 小腿向后折叠的弯曲角（正值=向后勾折）
    """
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    t_rad = math.radians(thigh_deg)
    kx = hip_pos[0] + math.sin(t_rad) * thigh_len
    ky = hip_pos[1] + math.cos(t_rad) * thigh_len

    shin_deg = thigh_deg - knee_bend_deg
    s_rad = math.radians(shin_deg)
    ax = kx + math.sin(s_rad) * shin_len
    ay = ky + math.cos(s_rad) * shin_len

    c_mid = COL_PANT_DARK if is_back else COL_PANT_MID
    c_high = COL_PANT_MID if is_back else COL_PANT_HIGH
    c_dark = (17, 21, 30, 255) if is_back else COL_PANT_DARK

    draw_thick_capsule(d, hip_pos, (kx, ky), 4.5, 3.6, c_mid)
    draw_thick_capsule(d, (kx, ky), (ax, ay), 3.4, 2.7, c_dark)

    # 受光前侧高光条
    hx0 = hip_pos[0] + math.cos(t_rad) * 1.6
    hy0 = hip_pos[1] - math.sin(t_rad) * 1.6
    hx1 = kx + math.cos(t_rad) * 1.3
    hy1 = ky - math.sin(t_rad) * 1.3
    d.line([(hx0, hy0), (hx1, hy1)], fill=c_high, width=2)

    # 战术双绑带 + 外侧深灰战术大腿袋（与原画 idle_legs 视觉密度 100% 统一！）
    mx = hip_pos[0] + (kx - hip_pos[0]) * 0.42
    my = hip_pos[1] + (ky - hip_pos[1]) * 0.42
    nx, ny = math.cos(t_rad) * 3.8, -math.sin(t_rad) * 3.8
    d.line([(mx - nx, my - ny), (mx + nx, my + ny)], fill=COL_STRAP, width=2)
    mx2 = hip_pos[0] + (kx - hip_pos[0]) * 0.64
    my2 = hip_pos[1] + (ky - hip_pos[1]) * 0.64
    d.line([(mx2 - nx * 0.9, my2 - ny * 0.9), (mx2 + nx * 0.9, my2 + ny * 0.9)], fill=COL_STRAP, width=1)
    if not is_back:
        # 近景大腿外侧战术包体块
        px = mx - math.cos(t_rad) * 2.4
        py = my + math.sin(t_rad) * 2.4
        d.ellipse((px - 2.3, py - 2.6, px + 2.3, py + 2.6), fill=(26, 31, 41, 255))
        d.point((int(round(px)), int(round(py - 1))), fill=COL_PANT_HIGH)

    layer = v2.add_pixel_outline(layer, COL_OUTLINE)

    darken = 0.74 if is_back else 1.0
    boot_angle = -shin_deg + ankle_deg
    v2.stamp_part(layer, parts["boot"][0], parts["boot"][1], (ax, ay - 1.2), scale * 0.96, boot_angle, darken=darken)
    v2.stamp_part(layer, parts["knee"][0], parts["knee"][1], (kx + 0.9, ky), scale * 0.98, -thigh_deg * 0.45, darken=darken)

    bbox = layer.getbbox()
    lowest_y = float(bbox[3]) if bbox else ay + 10.0
    return layer, lowest_y


def render_arm_segment(pauldron, shoulder, elbow, hand, blade_tip=None, is_back=False, glint_at=None, glint_r=5) -> Image.Image:
    """绘制全身近战格斗用的 2-bone 高质感手臂 + 可选 M9 军用锯齿刺刀 + 出鞘冷钢星芒。"""
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    c_dark = (18, 23, 32, 255) if is_back else COL_SLEEVE_DARK
    c_mid = (30, 38, 50, 255) if is_back else COL_SLEEVE_MID
    c_hi = (44, 56, 72, 255) if is_back else COL_SLEEVE_HIGH
    c_glove = COL_GLOVE_DARK if is_back else COL_GLOVE_MID

    if blade_tip is not None:
        arms.draw_tactical_blade(d, grip=hand, tip=blade_tip, width=2.6, ember_edge=True)

    # 上臂与小臂
    draw_thick_capsule(d, shoulder, elbow, 3.1, 2.5, c_dark)
    draw_thick_capsule(d, (shoulder[0], shoulder[1] - 0.8), (elbow[0], elbow[1] - 0.8), 2.0, 1.6, c_mid)
    draw_thick_capsule(d, elbow, hand, 2.4, 2.0, c_mid)
    draw_thick_capsule(d, (elbow[0], elbow[1] - 0.7), (hand[0], hand[1] - 0.7), 1.4, 1.1, c_hi)
    # 战术手套
    d.ellipse((hand[0] - 2.6, hand[1] - 2.6, hand[0] + 2.6, hand[1] + 2.6), fill=c_glove)
    if not is_back:
        d.point((int(round(hand[0] + 1)), int(round(hand[1] - 1))), fill=COL_SLEEVE_HIGH)

    layer = v2.add_pixel_outline(layer, COL_OUTLINE)

    # 近景手臂叠回原画级 32-bit 金属肩甲（与素体零色差融合！）
    if not is_back and pauldron is not None:
        ox = int(round(shoulder[0] - 48.0))
        oy = int(round(shoulder[1] - 48.0))
        layer.alpha_composite(pauldron, (ox, oy))

    if glint_at is not None:
        arms.draw_glint_star(ImageDraw.Draw(layer), int(round(glint_at[0])), int(round(glint_at[1])), r=glint_r)
    return layer


def render_smear_arc(
    center: tuple[float, float],
    rx: float,
    ry: float,
    start_deg: float,
    end_deg: float,
    thickness_peak: float = 11.0,
    steps: int = 36,
    sparks: bool = True,
    tail_only: bool = False,
) -> Image.Image:
    """
    致敬 blue蓝云cloud 的硬核手绘像素 Smear 刀光涂抹层！
    - 角度采用屏幕坐标：0°=向右(+X), 90°=向下(+Y), -90°=向上(-Y)
    - start_deg -> end_deg：从起始拖尾扫向刀锋前沿（end_deg 处最亮最锋利！）
    - 纯白硬核心 + 冰白刃线 + 炽金余烬中层 + 深猩红尾焰，边缘锐利绝不发虚！
    """
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    cx, cy = center

    outer_pts = []
    inner_pts = []
    mid_pts = []
    core_inner_pts = []

    for i in range(steps + 1):
        u = i / float(steps)  # 0=尾端, 1=刀锋最前沿
        ang = math.radians(start_deg + (end_deg - start_deg) * u)
        ca, sa = math.cos(ang), math.sin(ang)

        # 经典月牙宽度包络：尾部尖细 -> 70% 处达到极厚爆发宽度 -> 刀尖锐利收锋！
        if tail_only:
            env = math.sin(u * math.pi) * (0.45 + 0.55 * u)
        else:
            env = (math.sin(u * math.pi) ** 0.72) * (0.38 + 0.72 * (u ** 0.65))
        th = thickness_peak * env

        ox = cx + ca * rx
        oy = cy + sa * ry
        ix = cx + ca * max(2.0, rx - th)
        iy = cy + sa * max(2.0, ry - th)
        mx = cx + ca * max(2.0, rx - th * 0.52)
        my = cy + sa * max(2.0, ry - th * 0.52)
        kx = cx + ca * max(2.0, rx - th * 0.30)
        ky = cy + sa * max(2.0, ry - th * 0.30)

        outer_pts.append((ox, oy))
        inner_pts.append((ix, iy))
        mid_pts.append((mx, my))
        core_inner_pts.append((kx, ky))

    # 1. 最外层暗红余烬扫尾（仅覆盖整条弧带，尾部渐隐）
    for i in range(steps):
        u = i / float(steps)
        quad = [outer_pts[i], outer_pts[i + 1], inner_pts[i + 1], inner_pts[i]]
        if tail_only:
            col = COL_SMEAR_EMBER if u > 0.45 else COL_SMEAR_CRIMSON
        else:
            col = COL_SMEAR_EMBER if u > 0.30 else COL_SMEAR_CRIMSON
        d.polygon(quad, fill=col)

    # 2. 中层炽金余烬能量带
    for i in range(int(steps * 0.15), steps):
        quad = [outer_pts[i], outer_pts[i + 1], mid_pts[i + 1], mid_pts[i]]
        d.polygon(quad, fill=COL_SMEAR_GOLD if not tail_only else COL_SMEAR_EMBER)

    # 3. 核心冷白/纯白极锐刀锋 Smear（视觉爆发力之魂！）
    if not tail_only:
        for i in range(int(steps * 0.28), steps):
            quad = [outer_pts[i], outer_pts[i + 1], core_inner_pts[i + 1], core_inner_pts[i]]
            col = COL_SMEAR_WHITE if i >= int(steps * 0.48) else COL_SMEAR_ICE
            d.polygon(quad, fill=col)
        # 刀锋最外沿 1px 纯白极光锋线
        d.line(outer_pts[int(steps * 0.22):], fill=COL_SMEAR_WHITE, width=1)
        # 一道帅气的内部速度裂纹线（pixel-art smear 灵魂细节！）
        d.line(mid_pts[int(steps * 0.35):int(steps * 0.88)], fill=COL_SMEAR_WHITE, width=1)
    else:
        d.line(outer_pts[int(steps * 0.40):], fill=COL_SMEAR_GOLD, width=1)
        d.line(outer_pts[int(steps * 0.65):], fill=COL_SMEAR_WHITE, width=1)

    # 硬边清理（保留锐利像素刀光，零半透明脏糊！）
    arr = np.array(layer)
    mask = arr[:, :, 3] >= 120
    arr[~mask] = [0, 0, 0, 0]
    arr[mask, 3] = 255
    layer = Image.fromarray(arr, "RGBA")

    # 刀锋飞溅余烬火星
    if sparks:
        ds = ImageDraw.Draw(layer)
        tip_x, tip_y = outer_pts[-1]
        mid_x, mid_y = outer_pts[int(steps * 0.62)]
        q_x, q_y = outer_pts[int(steps * 0.36)]
        pts_sp = [
            (tip_x + 3, tip_y - 2, COL_SMEAR_WHITE),
            (tip_x + 5, tip_y + 1, COL_SMEAR_GOLD),
            (mid_x + 4, mid_y - 3, COL_SMEAR_GOLD),
            (mid_x + 2, mid_y + 4, COL_SMEAR_EMBER),
            (q_x - 2, q_y - 3, COL_SMEAR_EMBER),
        ]
        for sx, sy, col in pts_sp:
            ix, iy = int(round(sx)), int(round(sy))
            if 1 <= ix < W - 2 and 1 <= iy < H - 2:
                ds.point((ix, iy), fill=col)
                if col == COL_SMEAR_WHITE:
                    ds.point((ix + 1, iy), fill=COL_SMEAR_GOLD)
    return layer


def compose_pose_frame(
    parts,
    hip_pos: tuple[float, float],
    torso_lean_deg: float,
    head_tilt_deg: float,
    front_leg_spec: tuple[float, float, float],
    back_leg_spec: tuple[float, float, float],
    scarf_layer: Image.Image,
    coat_layer: Image.Image,
    dust_layer: Image.Image | None = None,
    extra_back_layer: Image.Image | None = None,
    extra_front_layer: Image.Image | None = None,
    smear_layer: Image.Image | None = None,
    scale: float = 0.084,
    visor_gleam: bool = False,
    ground_snap: bool = True,
    max_snap_dy: float = 4.5,
):
    """
    通用高精 2D 原画分件合成引擎：
    - 统一按景深叠层：Dust -> Scarf -> CoatTail -> ExtraBack -> BackLeg -> Torso -> Head -> FrontLeg -> ExtraFront -> Smear
    - 自动计算肩膀挂点并返回精确相对画布中心 (48, 48) 的偏移，供武器手臂零误差贴合！
    """
    hx, hy = hip_pos
    lean_rad = math.radians(torso_lean_deg)
    neck_dx = math.sin(lean_rad) * 22.0
    neck_dy = -math.cos(lean_rad) * 22.0
    neck_pos = (hx + neck_dx - 1.2, hy + neck_dy)

    # 先算两只脚，以便做自动接地对齐（稳踩 y=90 绝不浮空或裁切！）
    l_bleg, by_low = render_leg_v3(parts, (hx + 1.0, hy + 1.5), *back_leg_spec, scale=scale, is_back=True)
    l_fleg, fy_low = render_leg_v3(parts, (hx - 1.0, hy + 1.5), *front_leg_spec, scale=scale, is_back=False)

    snap_dy = 0.0
    if ground_snap:
        lowest = max(by_low, fy_low)
        diff = GROUND_Y - lowest
        snap_dy = max(-max_snap_dy, min(max_snap_dy, diff))

    if abs(snap_dy) > 0.25:
        hy = hy + snap_dy
        hip_pos = (hx, hy)
        neck_pos = (hx + neck_dx - 1.2, hy + neck_dy)
        l_bleg, _ = render_leg_v3(parts, (hx + 1.0, hy + 1.5), *back_leg_spec, scale=scale, is_back=True)
        l_fleg, _ = render_leg_v3(parts, (hx - 1.0, hy + 1.5), *front_leg_spec, scale=scale, is_back=False)

    l_torso = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    v2.stamp_part(l_torso, parts["torso"][0], parts["torso"][1], hip_pos, scale, torso_lean_deg)

    l_head = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    v2.stamp_part(l_head, parts["head"][0], parts["head"][1], neck_pos, scale, head_tilt_deg)
    if visor_gleam:
        dh = ImageDraw.Draw(l_head)
        gx = int(round(neck_pos[0] + 2))
        gy = int(round(neck_pos[1] - 6))
        dh.line([(gx, gy - 1), (gx + 1, gy + 1)], fill=(255, 245, 190, 240), width=1)

    # 精确肩膀世界坐标（用于挂接武器手臂或近战手臂）
    sh_dx = math.sin(lean_rad) * 18.5
    sh_dy = -math.cos(lean_rad) * 18.5
    shoulder_pos = (hx + sh_dx - 3.6, hy + sh_dy + 2.2)

    layers = {}
    comp = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    order = [
        ("Dust", dust_layer),
        ("Scarf", scarf_layer),
        ("CoatTail", coat_layer),
        ("ExtraBack", extra_back_layer),
        ("BackLeg", l_bleg),
        ("Torso", l_torso),
        ("Head", l_head),
        ("FrontLeg", l_fleg),
        ("ExtraFront", extra_front_layer),
        ("Smear", smear_layer),
    ]
    for name, img in order:
        if img is not None:
            layers[name] = img
            comp.alpha_composite(img)
    return comp, layers, shoulder_pos, neck_pos, hip_pos


# ==============================================================================
# 1. Idle 8f — 原画满配双腿 + 战术微低戒备柔和 8 帧呼吸待机
# ==============================================================================
def build_idle8(parts):
    scale = 0.084
    base_hx, base_hy = 46.0, 53.5
    breath = [0.0, 0.25, 0.72, 1.18, 1.35, 1.08, 0.55, 0.14]
    frames, arm_offsets, arm_rots = [], [], []

    for f in range(8):
        phase = (f / 8.0) * 2.0 * math.pi
        b = breath[f]
        lag_b = breath[(f - 1) % 8]

        lean = 2.6 + b * 0.75
        head_tilt = 0.8 + b * 0.35
        lean_rad = math.radians(lean)

        hip_pos = (base_hx, base_hy)
        torso_pos = (base_hx + 0.3, base_hy + b * 0.78)
        neck_pos = (
            torso_pos[0] + math.sin(lean_rad) * 22.0 - 0.8,
            torso_pos[1] - math.cos(lean_rad) * 22.0,
        )
        sh_pos = (
            torso_pos[0] + math.sin(lean_rad) * 18.5 - 4.3,
            torso_pos[1] - math.cos(lean_rad) * 18.5 + 2.4 + (lag_b - b) * 0.45,
        )

        l_scarf = render_wave_scarf((neck_pos[0] - 5.2, neck_pos[1] + 2.0), phase, speed_mode="idle")
        l_coat = render_coat_tail_bezier((base_hx - 2.0, base_hy + 1.0), back_reach=19.5, drop=24.2, wave_amp=1.25, phase=phase)

        # 使用原画超精高细节 idle_legs（带完整大腿枪套与褶皱高光！），100% 守住顶级静态颜值！
        l_legs = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        v2.stamp_part(l_legs, parts["idle_legs"][0], parts["idle_legs"][1], hip_pos, scale, 0.0)

        l_torso = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        v2.stamp_part(l_torso, parts["torso"][0], parts["torso"][1], torso_pos, scale, lean)

        l_head = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        v2.stamp_part(l_head, parts["head"][0], parts["head"][1], neck_pos, scale, head_tilt)
        if f in (3, 4):
            dh = ImageDraw.Draw(l_head)
            gx = int(round(neck_pos[0] + (1 if f == 3 else 3)))
            gy = int(round(neck_pos[1] - 6))
            dh.line([(gx, gy - 1), (gx + 1, gy + 1)], fill=(255, 245, 190, 240), width=1)

        comp = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        for layer in (l_scarf, l_coat, l_legs, l_torso, l_head):
            comp.alpha_composite(layer)

        frames.append(comp)
        arm_offsets.append((round(sh_pos[0] - 48.0, 2), round(sh_pos[1] - 48.0, 2)))
        arm_rots.append(round(lag_b * 0.72, 2))
    return frames, arm_offsets, arm_rots


def build_arm_m4a1_sprint(pauldron: Image.Image) -> Image.Image:
    """
    士兵 76 式沉稳低姿抱枪冲刺臂（肩膀枢轴严格锁死 (48, 48)）：
    - 大臂与金属肩甲纹丝不动紧贴躯干，枪身微下压 12.5° 紧贴胸前形成前冲重心，
      与平射姿态切换极度干脆利落、零分离感！
    """
    arm_base = arms.build_arm_m4a1(Image.new("RGBA", (W, H), (0, 0, 0, 0)))
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    hi = arm_base.resize((W * 2, H * 2), Image.Resampling.NEAREST)
    hi_rot = hi.rotate(-12.5, resample=Image.Resampling.BICUBIC, center=(96, 96))
    gun_tilted = v2.hard_alpha(hi_rot.resize((W, H), Image.Resampling.LANCZOS), thresh=115)

    # 紧收胸前仅 1px，确保大臂根部 100% 焊死在肩甲之下绝不脱节！
    layer.alpha_composite(gun_tilted, (-1, 1))
    layer = v2.add_pixel_outline(layer, COL_OUTLINE)
    layer.alpha_composite(pauldron, (0, 0))
    return layer


def build_arm_pistol_sprint(arm_pistol: Image.Image, pauldron: Image.Image) -> Image.Image:
    """特工低姿战术冲刺持手枪臂（肩甲大臂锁死，手枪稳重下压 13.5° 紧收胸前！）。"""
    mask = Image.new("L", (W, H), 255)
    ImageDraw.Draw(mask).ellipse((39, 41, 55, 55), fill=0)
    gun_only = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gun_only.paste(arm_pistol, (0, 0), mask)

    hi = gun_only.resize((W * 2, H * 2), Image.Resampling.NEAREST)
    hi_rot = hi.rotate(-13.5, resample=Image.Resampling.BICUBIC, center=(96, 96))
    tilted = v2.hard_alpha(hi_rot.resize((W, H), Image.Resampling.LANCZOS), thresh=115)

    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    layer.alpha_composite(tilted, (-1, 1))
    layer = v2.add_pixel_outline(layer, COL_OUTLINE)
    layer.alpha_composite(pauldron, (0, 0))
    return layer


# ==============================================================================
# 2. Run 8f — Mixamo Rifle Run.fbx 真人动捕 2D 骨骼直接驱动！！
# ==============================================================================
def build_run8_from_mocap(parts):
    mocap = json.loads(MOCAP_JSON.read_text(encoding="utf-8"))["frames"]
    # 从 F1 (Push-off) 作为 RunLoop 第 0 帧，完美衔接 RunStart 末帧！
    order = [1, 2, 3, 4, 5, 6, 7, 0]
    scale = 0.084

    frames = []
    aim_offsets, aim_rots = [], []
    sprint_offsets, sprint_rots = [], []

    leans, hips_y = [], []
    for k, idx in enumerate(order):
        fr = mocap[idx]
        # 强化冲锋重心：紧贴 Mixamo 真实前倾 25°~28.5°，叠加步频呼吸微摆（蹬出最猛、腾空微舒）！
        stride_pulse = math.sin((k / 4.0) * math.pi) * 1.6
        lean = max(24.0, min(29.0, fr["torso_lean_deg"] * 0.89 + stride_pulse))
        leans.append(lean)
        hips_y.append(fr["joints_2d"]["Hips"][1])

    mean_hy = sum(hips_y) / len(hips_y)

    for k, idx in enumerate(order):
        fr = mocap[idx]
        phase = (k / 8.0) * 2.0 * math.pi
        lean = leans[k]
        # 头部稳视前方目标（保留 5.5°~7.5° 猎豹冲刺锐感！）
        head_tilt = 5.8 + (lean - 26.0) * 0.45

        hy = 54.8 + (hips_y[k] - mean_hy) * 1.15
        hx = 45.2 + (fr["joints_2d"]["Hips"][0] - 47.0) * 0.75

        l_th = fr["left_leg"]["thigh_deg"]
        l_kb = max(6.0, fr["left_leg"]["knee_bend_deg"])
        r_th = fr["right_leg"]["thigh_deg"]
        r_kb = max(6.0, fr["right_leg"]["knee_bend_deg"])

        def enhance_leg(th, kb):
            if th < -12.0:
                th = th * 1.32 - 4.0
                kb = max(8.0, kb * 0.82)
            elif th > 25.0:
                th = th * 1.06
            shin = th - kb
            if th > 24.0 and kb < 32.0:
                ank = -14.0
            elif th < -15.0:
                ank = 18.0
            elif kb > 75.0:
                ank = 14.0
            else:
                ank = max(-10.0, min(12.0, -shin * 0.18))
            return (th, kb, ank)

        fleg = enhance_leg(l_th, l_kb)
        bleg = enhance_leg(r_th, r_kb)

        # 脚底尘烟全面交由 Godot 世界坐标渐隐尘云系统演出，精灵表内零硬切闪烁尘块！
        l_dust = None

        lean_rad = math.radians(lean)
        neck_est = (hx + math.sin(lean_rad) * 22.0 - 1.2, hy - math.cos(lean_rad) * 22.0)

        l_scarf = render_wave_scarf((neck_est[0] - 5.5, neck_est[1] + 2.2), phase, speed_mode="run")
        l_coat = render_coat_tail_bezier((hx - 2.5, hy + 0.5), back_reach=29.5, drop=16.5, wave_amp=3.8, phase=phase)

        is_flight = k in (1, 5)
        comp, _, sh_pos, _, _ = compose_pose_frame(
            parts, (hx, hy - (1.2 if is_flight else 0.0)), lean, head_tilt, fleg, bleg,
            l_scarf, l_coat, dust_layer=l_dust, scale=scale,
            ground_snap=(not is_flight), max_snap_dy=4.0
        )
        frames.append(comp)

        lag_k = (k - 1) % 8
        lag_lean = leans[lag_k]
        # 1) 边跑边开枪「端枪平射」挂点（肩甲 100% 焊死在躯干肩窝 sh_pos，零分离！）
        aim_dx = sh_pos[0] - 48.0 - 0.8
        aim_dy = sh_pos[1] - 48.0 + 0.5
        aim_rot = (lag_lean - 26.0) * 0.30
        aim_offsets.append((round(aim_dx, 2), round(aim_dy, 2)))
        aim_rots.append(round(aim_rot, 2))

        # 2) 纯冲刺「士兵 76 稳重低姿抱枪」挂点：
        #    大臂与肩甲死锁在躯干肩窝 sh_pos 上绝不脱离！只给枪身极克制的 ±1.4° 随步轻呼吸，稳健霸气！
        sprint_dx = sh_pos[0] - 48.0 - 0.9
        sprint_dy = sh_pos[1] - 48.0 + 0.7
        sprint_rot = math.sin(phase * 2.0) * 1.4
        sprint_offsets.append((round(sprint_dx, 2), round(sprint_dy, 2)))
        sprint_rots.append(round(sprint_rot, 2))

    return frames, aim_offsets, aim_rots, sprint_offsets, sprint_rots


# ==============================================================================
# 3. RunStart 2f (起步爆发) & RunStop 5f (5 帧超丝滑急停刹车 + 围巾完整翻越回落弧线!!)
# ==============================================================================
def build_run_start2(parts):
    scale = 0.084
    frames, arm_offsets, arm_rots = [], [], []

    specs = [
        # F0: 屈膝低重心前扑蓄力
        dict(
            hip=(45.0, 57.5), lean=18.0, head=4.5,
            fleg=(28.0, 44.0, 6.0), bleg=(-24.0, 26.0, 14.0),
            scarf_main=[(46, 37), (34, 39), (22, 46), (11, 51)],
            scarf_sub=[(45, 40), (34, 45), (23, 53), (15, 59)],
            coat=(22.0, 20.5, 2.0, 0.2, 0.0),
        ),
        # F1: 后脚爆蹬迈出第一大步，无缝滑入 Run8[0]！
        dict(
            hip=(46.2, 55.2), lean=26.5, head=6.0,
            fleg=(46.0, 58.0, 6.0), bleg=(-34.0, 18.0, 18.0),
            scarf_main=[(50, 35), (36, 35), (22, 39), (10, 40)],
            scarf_sub=[(48, 38), (35, 41), (22, 46), (13, 49)],
            coat=(27.5, 18.0, 3.0, 0.8, 0.0),
        ),
    ]
    for sp in specs:
        l_scarf = draw_dual_scarf_bezier(sp["scarf_main"], sp["scarf_sub"], sparks=[(10, 43, True)])
        l_coat = render_coat_tail_bezier((sp["hip"][0] - 2.0, sp["hip"][1] + 1.0), *sp["coat"])
        comp, _, sh_pos, _, _ = compose_pose_frame(
            parts, sp["hip"], sp["lean"], sp["head"], sp["fleg"], sp["bleg"],
            l_scarf, l_coat, dust_layer=None, scale=scale, ground_snap=True, max_snap_dy=3.5
        )
        frames.append(comp)
        arm_offsets.append((round(sh_pos[0] - 48.0 - 0.5, 2), round(sh_pos[1] - 48.0 + 0.9, 2)))
        arm_rots.append(round((sp["lean"] - 18.0) * 0.40, 2))
    return frames, arm_offsets, arm_rots


def build_run_stop5(parts):
    """
    5 帧电影级丝滑急停刹车滑步（彻底消灭围巾瞬移复位！）：
    F0(85ms) 狠蹬刹地、围巾掀起翻越兜帽顶
    -> F1(78ms) 惯性前甩峰值（王点赞的专业帅气定格！）
    -> F2(65ms) 关键顶沿回折中割帧（围巾沿兜帽上方顺滑向后折返！）
    -> F3(58ms) 重心站稳、围巾优雅后垂回落
    -> F4(54ms) 阻尼定格无缝切回 Idle8[0]！
    """
    scale = 0.084
    frames, arm_offsets, arm_rots = [], [], []

    specs = [
        # F0: 狠蹬刹地启动！身体猛然向后仰 -9.5°，前靴狠蹬滑步，红围巾从背后高高掀起掠过兜帽正上方！
        dict(
            hip=(44.8, 55.2), lean=-9.5, head=2.5,
            fleg=(38.0, 15.0, -18.0), bleg=(-19.0, 44.0, 8.0),
            scarf_main=[(38, 35), (22, 21), (30, 12), (45, 12)],
            scarf_sub=[(37, 38), (22, 29), (26, 21), (37, 20)],
            sparks=[(47, 11, True), (39, 18, False)],
            coat=(16.0, 21.0, 2.8, 0.9, 8.0),
        ),
        # F1: 刹车惯性峰值（Overshoot Peak）！前膝吃重微屈，红围巾彻底甩到兜帽右前上方最远处，风衣前扬！
        dict(
            hip=(45.2, 56.4), lean=-8.0, head=2.0,
            fleg=(35.0, 18.0, -15.0), bleg=(-18.0, 40.0, 6.0),
            scarf_main=[(39, 36), (27, 19), (41, 11), (59, 15)],
            scarf_sub=[(38, 39), (25, 27), (34, 19), (48, 22)],
            sparks=[(61, 14, True), (50, 20, True)],
            coat=(14.0, 22.0, 2.4, 1.4, 11.5),
        ),
        # F2: 关键中割回折帧！身体回正至 -2.5°，红围巾顺着兜帽顶部平滑向后上方收卷折返（绝不瞬移！）
        dict(
            hip=(45.8, 55.4), lean=-2.5, head=1.5,
            fleg=(26.0, 24.0, -8.0), bleg=(-15.0, 28.0, 4.0),
            scarf_main=[(41, 35), (30, 20), (28, 15), (35, 19)],
            scarf_sub=[(40, 38), (29, 28), (26, 24), (28, 29)],
            sparks=[(33, 16, True)],
            coat=(16.5, 22.8, 2.0, 2.0, 5.5),
        ),
        # F3: 优雅后垂回落！重心站稳，围巾自然舒展飘落到身左后方，风衣回归后摆！
        dict(
            hip=(46.0, 54.6), lean=1.2, head=1.2,
            fleg=(19.0, 21.0, -2.0), bleg=(-13.0, 16.0, 1.0),
            scarf_main=[(41, 35), (29, 27), (19, 32), (14, 41)],
            scarf_sub=[(40, 38), (30, 35), (21, 42), (17, 50)],
            sparks=[(13, 40, False)],
            coat=(18.5, 23.2, 1.5, 2.5, 1.5),
        ),
        # F4: 阻尼定格，100% 丝滑融入 Idle8[0]！
        dict(
            hip=(46.0, 54.0), lean=2.8, head=0.9,
            fleg=(15.0, 18.0, 2.0), bleg=(-12.0, 11.0, -1.0),
            scarf_main=[(41, 35), (30, 38), (20, 44), (12, 48)],
            scarf_sub=[(40, 38), (30, 43), (22, 50), (16, 55)],
            sparks=[(11, 47, False)],
            coat=(19.4, 23.6, 1.2, 0.0, 0.0),
        ),
    ]
    for sp in specs:
        l_scarf = draw_dual_scarf_bezier(sp["scarf_main"], sp["scarf_sub"], sparks=sp["sparks"])
        l_coat = render_coat_tail_bezier((sp["hip"][0] - 2.0, sp["hip"][1] + 1.0), *sp["coat"])
        comp, _, sh_pos, _, _ = compose_pose_frame(
            parts, sp["hip"], sp["lean"], sp["head"], sp["fleg"], sp["bleg"],
            l_scarf, l_coat, dust_layer=None, scale=scale, ground_snap=True, max_snap_dy=3.5
        )
        frames.append(comp)
        arm_offsets.append((round(sh_pos[0] - 48.0 - 0.6, 2), round(sh_pos[1] - 48.0 + 0.5, 2)))
        arm_rots.append(round(sp["lean"] * 0.42, 2))
    return frames, arm_offsets, arm_rots


# ==============================================================================
# 4. Full-Body Slash Combo 1 (6f 正手斜下重斩) & Combo 2 (6f 反手上撩连斩)
#    彻底告别「小鸭子划水」！全身跨步弓箭步 + 拧腰拧肩 + 巨幅手绘像素 Smear + 可取消收刀！
# ==============================================================================
def build_slash_combo1_6f(parts, pauldron):
    """6 帧全身正手大弧斜下重斩：F0 扭腰高举蓄势 -> F1 爆步劈斩+巨幅 Smear -> F2 斩透贯通 -> F3~F5 独立收刀回防！"""
    scale = 0.084
    frames = []

    specs = [
        # F0: Anticipation 扭腰大引弓蓄势（手臂拉到头后上方，100% 露出发光琥珀目镜，张力爆表！）
        dict(
            hip=(41.5, 56.5), lean=-11.5, head=3.0,
            fleg=(24.0, 32.0, -4.0), bleg=(-22.0, 26.0, 10.0),
            scarf_m=[(36, 36), (24, 34), (13, 39), (5, 46)],
            scarf_s=[(35, 39), (24, 42), (15, 48), (9, 55)],
            coat=(19.0, 22.0, 2.0, 0.4, 2.0),
            back_arm=((41, 39), (48, 45), (54, 43)),  # 左手前伸瞄准格挡位
            front_arm=((35, 39), (28, 31), (27, 21), (15, 11)),  # 右臂大幅后拉蓄刃，绝不遮脸！
            glint=(15, 11, 6),
            smear=None,
            dust=[(32, 89, 3, 2, "mid")],
        ),
        # F1: ACTIVE 爆裂前跨步斜斩 + 完整无切边巨幅冷白/炽焰像素 Smear 弧光！！
        dict(
            hip=(46.5, 57.5), lean=28.0, head=8.0,
            fleg=(40.0, 44.0, -6.0), bleg=(-38.0, 16.0, 18.0),
            scarf_m=[(48, 36), (34, 31), (19, 30), (5, 33)],
            scarf_s=[(46, 39), (33, 38), (20, 41), (9, 46)],
            coat=(30.0, 15.0, 4.2, 1.3, 0.0),
            back_arm=((50, 39), (40, 44), (33, 43)),  # 左臂大幅后摆对冲发力！
            front_arm=((51, 39), (62, 42), (72, 47), (87, 57)),  # 右臂极限拉长劈穿且绝不碰边！
            glint=None,
            smear=dict(center=(46.5, 44.5), rx=41.5, ry=35.0, start_deg=-118.0, end_deg=34.0, thickness_peak=13.0, tail_only=False),
            dust=[(30, 88, 5, 2, "mid"), (21, 89, 3, 2, "fade"), (58, 89, 3, 1, "mid")],
        ),
        # F2: ACTIVE 斩透贯通 Follow-through（弓箭步锁死，刀尖切到低位，残余炽焰曳尾！）
        dict(
            hip=(48.0, 58.2), lean=30.0, head=9.0,
            fleg=(42.0, 48.0, -4.0), bleg=(-40.0, 18.0, 20.0),
            scarf_m=[(50, 37), (36, 33), (22, 35), (8, 39)],
            scarf_s=[(48, 40), (35, 41), (23, 45), (12, 51)],
            coat=(28.5, 16.5, 3.4, 2.0, 0.0),
            back_arm=((51, 40), (41, 46), (34, 46)),
            front_arm=((52, 40), (62, 48), (68, 58), (81, 72)),  # 刀尖完全斜劈到底！
            glint=(81, 72, 4),
            smear=dict(center=(48.0, 46.0), rx=38.5, ry=33.0, start_deg=-48.0, end_deg=44.0, thickness_peak=6.5, tail_only=True),
            dust=[(64, 89, 4, 2, "fade"), (28, 88, 3, 2, "fade")],
        ),
        # F3: RECOVERY 1 — 卸力定势（可被开火/连斩/翻滚无缝打断！）
        dict(
            hip=(47.5, 56.8), lean=21.0, head=6.0,
            fleg=(34.0, 38.0, -2.0), bleg=(-30.0, 18.0, 12.0),
            scarf_m=[(47, 36), (35, 34), (24, 39), (14, 46)],
            scarf_s=[(46, 39), (35, 41), (26, 48), (18, 55)],
            coat=(24.0, 19.0, 2.4, 2.6, 2.0),
            back_arm=((49, 39), (44, 46), (42, 48)),
            front_arm=((49, 39), (57, 47), (62, 55), (75, 63)),
            glint=None,
            smear=None,
            dust=[(61, 89, 2, 1, "fade")],
        ),
        # F4: RECOVERY 2 — 优雅收腰转刀归鞘
        dict(
            hip=(47.5, 55.2), lean=11.0, head=3.0,
            fleg=(22.0, 26.0, 2.0), bleg=(-20.0, 14.0, 5.0),
            scarf_m=[(46, 35), (34, 37), (22, 43), (13, 48)],
            scarf_s=[(45, 38), (34, 43), (24, 50), (17, 56)],
            coat=(21.5, 22.0, 1.6, 3.1, 0.0),
            back_arm=((48, 38), (47, 45), (51, 46)),
            front_arm=((46, 38), (49, 47), (54, 49), (65, 45)),
            glint=None,
            smear=None,
            dust=[],
        ),
        # F5: RECOVERY 3 — 帅气回防准备重新抬枪！
        dict(
            hip=(46.0, 54.2), lean=4.0, head=1.2,
            fleg=(15.0, 19.0, 3.0), bleg=(-13.0, 11.0, -1.0),
            scarf_m=[(42, 35), (31, 39), (20, 45), (12, 49)],
            scarf_s=[(41, 38), (31, 44), (22, 51), (16, 56)],
            coat=(19.5, 23.5, 1.2, 0.2, 0.0),
            back_arm=((46, 37), (51, 43), (57, 42)),
            front_arm=((42, 37), (47, 44), (54, 43), None),  # 已归鞘，顺滑切回武器槽
            glint=None,
            smear=None,
            dust=[],
        ),
    ]

    for sp in specs:
        l_scarf = draw_dual_scarf_bezier(sp["scarf_m"], sp["scarf_s"], sparks=[(sp["scarf_m"][-1][0] - 2, sp["scarf_m"][-1][1], True)])
        l_coat = render_coat_tail_bezier((sp["hip"][0] - 2.5, sp["hip"][1] + 1.0), *sp["coat"])
        l_dust = draw_dust_puffs(sp["dust"]) if sp["dust"] else None

        ba = sp["back_arm"]
        l_back_arm = render_arm_segment(None, ba[0], ba[1], ba[2], blade_tip=None, is_back=True)

        fa = sp["front_arm"]
        glint_at = (sp["glint"][0], sp["glint"][1]) if sp["glint"] else None
        glint_r = sp["glint"][2] if sp["glint"] else 5
        l_front_arm = render_arm_segment(pauldron, fa[0], fa[1], fa[2], blade_tip=fa[3], is_back=False, glint_at=glint_at, glint_r=glint_r)

        l_smear = render_smear_arc(**sp["smear"]) if sp["smear"] else None

        comp, _, _, _, _ = compose_pose_frame(
            parts, sp["hip"], sp["lean"], sp["head"], sp["fleg"], sp["bleg"],
            l_scarf, l_coat, dust_layer=l_dust,
            extra_back_layer=l_back_arm, extra_front_layer=l_front_arm, smear_layer=l_smear,
            scale=scale, ground_snap=True, max_snap_dy=3.5
        )
        frames.append(comp)
    return frames


def build_slash_combo2_6f(parts, pauldron):
    """6 帧全身反手上撩连斩（与 Combo 1 交替连打：低蹲蓄力 -> 暴起逆月牙上撩 Smear -> 高位旋刀归鞘！）。"""
    scale = 0.084
    frames = []

    specs = [
        # F0: Anticipation 极低潜步压腰蓄势（承接斜下劈后的低姿，倒握 M9 沉于腰后下方！）
        dict(
            hip=(44.0, 59.0), lean=23.0, head=7.0,
            fleg=(34.0, 50.0, -4.0), bleg=(-32.0, 32.0, 14.0),
            scarf_m=[(46, 39), (33, 38), (20, 42), (9, 47)],
            scarf_s=[(45, 42), (33, 44), (21, 50), (13, 56)],
            coat=(26.0, 18.0, 2.5, 0.8, 0.0),
            back_arm=((48, 41), (54, 48), (58, 46)),
            front_arm=((47, 41), (42, 51), (44, 58), (30, 66)),  # 反手低沉蓄刃！
            glint=(30, 66, 6),
            smear=None,
            dust=[(34, 89, 4, 2, "mid")],
        ),
        # F1: ACTIVE 下肢蹬直暴起 + 完整无切边逆月牙冲天 Smear 上撩斩！！
        dict(
            hip=(47.5, 53.0), lean=10.0, head=2.0,
            fleg=(34.0, 26.0, -8.0), bleg=(-32.0, 12.0, 18.0),
            scarf_m=[(46, 32), (32, 25), (18, 22), (6, 25)],
            scarf_s=[(44, 35), (31, 31), (18, 33), (9, 39)],
            coat=(28.0, 16.0, 4.0, 1.8, 0.0),
            back_arm=((48, 35), (39, 43), (33, 48)),
            front_arm=((47, 35), (58, 32), (68, 25), (83, 14)),
            glint=None,
            smear=dict(center=(47.0, 44.5), rx=41.5, ry=35.5, start_deg=88.0, end_deg=-46.0, thickness_peak=13.0, tail_only=False),
            dust=[(32, 88, 5, 2, "mid"), (24, 89, 3, 2, "fade")],
        ),
        # F2: ACTIVE 撩顶贯通（右臂斜指苍穹，炽焰曳尾收锋，星芒完全在画布内！）
        dict(
            hip=(48.5, 53.8), lean=6.0, head=-1.0,
            fleg=(32.0, 24.0, -6.0), bleg=(-30.0, 14.0, 14.0),
            scarf_m=[(45, 32), (32, 26), (19, 27), (8, 33)],
            scarf_s=[(44, 35), (32, 33), (20, 37), (11, 44)],
            coat=(26.0, 18.5, 3.2, 2.4, 0.0),
            back_arm=((47, 35), (40, 44), (36, 49)),
            front_arm=((46, 35), (55, 29), (62, 22), (73, 12)),
            glint=(73, 12, 4),
            smear=dict(center=(47.5, 43.0), rx=38.0, ry=33.0, start_deg=26.0, end_deg=-56.0, thickness_peak=6.5, tail_only=True),
            dust=[(32, 89, 3, 1, "fade")],
        ),
        # F3: RECOVERY 1 — 高位回旋压刀（可无缝取消）
        dict(
            hip=(49.5, 54.5), lean=7.0, head=1.0,
            fleg=(26.0, 24.0, -2.0), bleg=(-24.0, 16.0, 8.0),
            scarf_m=[(47, 34), (35, 33), (24, 38), (14, 44)],
            scarf_s=[(46, 37), (35, 39), (25, 45), (17, 52)],
            coat=(23.0, 21.0, 2.2, 2.9, 0.0),
            back_arm=((48, 36), (45, 44), (47, 46)),
            front_arm=((47, 36), (56, 36), (63, 35), (76, 31)),
            glint=None,
            smear=None,
            dust=[],
        ),
        # F4: RECOVERY 2 — 顺势下收转刃归鞘
        dict(
            hip=(47.5, 54.8), lean=5.5, head=1.5,
            fleg=(20.0, 22.0, 1.0), bleg=(-18.0, 14.0, 3.0),
            scarf_m=[(44, 35), (33, 38), (22, 44), (13, 48)],
            scarf_s=[(43, 38), (33, 43), (23, 50), (16, 56)],
            coat=(20.5, 22.8, 1.5, 3.3, 0.0),
            back_arm=((47, 37), (49, 44), (53, 45)),
            front_arm=((45, 37), (50, 45), (56, 46), (67, 48)),
            glint=None,
            smear=None,
            dust=[],
        ),
        # F5: RECOVERY 3 — 利落回防待命
        dict(
            hip=(46.0, 54.2), lean=4.0, head=1.2,
            fleg=(15.0, 19.0, 3.0), bleg=(-13.0, 11.0, -1.0),
            scarf_m=[(42, 35), (31, 39), (20, 45), (12, 49)],
            scarf_s=[(41, 38), (31, 44), (22, 51), (16, 56)],
            coat=(19.5, 23.5, 1.2, 0.2, 0.0),
            back_arm=((46, 37), (51, 43), (57, 42)),
            front_arm=((42, 37), (47, 44), (54, 43), None),
            glint=None,
            smear=None,
            dust=[],
        ),
    ]

    for sp in specs:
        l_scarf = draw_dual_scarf_bezier(sp["scarf_m"], sp["scarf_s"], sparks=[(sp["scarf_m"][-1][0] - 2, sp["scarf_m"][-1][1], True)])
        l_coat = render_coat_tail_bezier((sp["hip"][0] - 2.5, sp["hip"][1] + 1.0), *sp["coat"])
        l_dust = draw_dust_puffs(sp["dust"]) if sp["dust"] else None

        ba = sp["back_arm"]
        l_back_arm = render_arm_segment(None, ba[0], ba[1], ba[2], blade_tip=None, is_back=True)

        fa = sp["front_arm"]
        glint_at = (sp["glint"][0], sp["glint"][1]) if sp["glint"] else None
        glint_r = sp["glint"][2] if sp["glint"] else 5
        l_front_arm = render_arm_segment(pauldron, fa[0], fa[1], fa[2], blade_tip=fa[3], is_back=False, glint_at=glint_at, glint_r=glint_r)

        l_smear = render_smear_arc(**sp["smear"]) if sp["smear"] else None

        comp, _, _, _, _ = compose_pose_frame(
            parts, sp["hip"], sp["lean"], sp["head"], sp["fleg"], sp["bleg"],
            l_scarf, l_coat, dust_layer=l_dust,
            extra_back_layer=l_back_arm, extra_front_layer=l_front_arm, smear_layer=l_smear,
            scale=scale, ground_snap=True, max_snap_dy=3.5
        )
        frames.append(comp)
    return frames


# ==============================================================================
# 5. Hurt 2f — 受击后仰硬直（带真实吃痛张力！）
# ==============================================================================
def build_hurt2(parts):
    scale = 0.084
    frames, arm_offsets, arm_rots = [], [], []

    specs = [
        dict(
            hip=(43.0, 55.5), lean=-17.0, head=-12.0,
            fleg=(24.0, 18.0, -10.0), bleg=(-14.0, 32.0, 6.0),
            # 受击震飞：围巾从后颈猛然向左上方扬起炸开，绝不穿脸挡枪！
            scarf_m=[(34, 36), (24, 24), (16, 17), (10, 19)],
            scarf_s=[(33, 39), (21, 32), (12, 29), (7, 34)],
            coat=(16.0, 21.5, 2.8, 1.5, 8.0),
            dust=[(52, 89, 4, 2, "mid"), (45, 89, 3, 2, "fade")],
        ),
        dict(
            hip=(44.5, 55.2), lean=-7.0, head=-4.0,
            fleg=(20.0, 24.0, -4.0), bleg=(-15.0, 20.0, 4.0),
            scarf_m=[(39, 36), (28, 30), (18, 34), (10, 41)],
            scarf_s=[(38, 39), (28, 37), (19, 44), (13, 51)],
            coat=(18.5, 22.5, 1.8, 2.2, 3.0),
            dust=[(50, 89, 2, 1, "fade")],
        ),
    ]
    for sp in specs:
        l_scarf = draw_dual_scarf_bezier(sp["scarf_m"], sp["scarf_s"])
        l_coat = render_coat_tail_bezier((sp["hip"][0] - 2.0, sp["hip"][1] + 1.0), *sp["coat"])
        l_dust = draw_dust_puffs(sp["dust"])
        comp, _, sh_pos, _, _ = compose_pose_frame(
            parts, sp["hip"], sp["lean"], sp["head"], sp["fleg"], sp["bleg"],
            l_scarf, l_coat, dust_layer=l_dust, scale=scale, ground_snap=True, max_snap_dy=3.5
        )
        frames.append(comp)
        arm_offsets.append((round(sh_pos[0] - 48.0 - 1.0, 2), round(sh_pos[1] - 48.0 + 1.2, 2)))
        arm_rots.append(round(sp["lean"] * 0.75, 2))
    return frames, arm_offsets, arm_rots


# ==============================================================================
# 导出工具：SpriteSheet + 4x 接触检视表 + 共享全局调色板零失真 4x GIF
# ==============================================================================
def save_sheet(frames: list[Image.Image], path: Path):
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet = Image.new("RGBA", (W * len(frames), H), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        sheet.paste(fr, (i * W, 0), fr)
    sheet.save(path)


def overlay_gun_frames(body_frames, arm_tex, offsets, rots):
    out = []
    for fr, (dx, dy), rot in zip(body_frames, offsets, rots):
        c = fr.copy()
        a = arm_tex
        if abs(rot) > 0.2:
            a = arm_tex.rotate(-rot, resample=Image.Resampling.NEAREST, center=(48, 48))
        c.alpha_composite(a, (int(round(dx)), int(round(dy))))
        out.append(c)
    return out


def save_contact_and_gif(tag: str, frames: list[Image.Image], durations_ms: list[int], zoom: int = 3):
    OUT_PREVIEW.mkdir(parents=True, exist_ok=True)
    n = len(frames)

    # 1. 接触检视表（带地面红线与帧号/毫秒标注）
    cw, ch = W * zoom, H * zoom
    contact = Image.new("RGBA", (cw * n, ch), (28, 24, 38, 255))
    cd = ImageDraw.Draw(contact)
    gy = int(GROUND_Y * zoom)
    cd.rectangle((0, int(74 * zoom), contact.width, contact.height), fill=(38, 33, 52, 255))
    cd.line([(0, gy), (contact.width, gy)], fill=(242, 118, 40, 175), width=2)
    for i, fr in enumerate(frames):
        z = fr.resize((cw, ch), Image.Resampling.NEAREST)
        contact.alpha_composite(z, (i * cw, 0))
        cd.line([(i * cw, 0), (i * cw, ch)], fill=(76, 68, 102, 140), width=1)
        cd.text((i * cw + 8, 8), f"F{i} ({durations_ms[i]}ms)", fill=(254, 228, 102, 255))
    contact_path = OUT_PREVIEW / f"{tag}_contact_{zoom}x.png"
    contact.save(contact_path)

    # 2. 共享全局调色板零花色 4x GIF！
    gz = 4
    gw, gh = W * gz, H * gz
    rgb_frames = []
    for fr in frames:
        bg = Image.new("RGBA", (gw, gh), (28, 24, 38, 255))
        gd = ImageDraw.Draw(bg)
        gd.rectangle((0, int(74 * gz), gw, gh), fill=(38, 33, 52, 255))
        gd.ellipse((int(30 * gz), int(87 * gz), int(64 * gz), int(93 * gz)), fill=(16, 13, 22, 165))
        bg.alpha_composite(fr.resize((gw, gh), Image.Resampling.NEAREST))
        rgb_frames.append(bg.convert("RGB"))

    # 拼全帧长条建一张 128 色共享主调色板（杜绝多帧花色伪影！）
    strip = Image.new("RGB", (gw * n, gh))
    for i, im in enumerate(rgb_frames):
        strip.paste(im, (i * gw, 0))
    master_pal = strip.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal_frames = [im.quantize(palette=master_pal, dither=Image.Dither.NONE) for im in rgb_frames]

    gif_path = OUT_PREVIEW / f"{tag}_preview_4x.gif"
    pal_frames[0].save(
        gif_path,
        save_all=True,
        append_images=pal_frames[1:],
        duration=durations_ms,
        loop=0,
        optimize=False,
    )
    return contact_path, gif_path


def export_aseprite_from_frames(tag: str, frames: list[Image.Image], frame_ms: int):
    if not Path(ASEPRITE_EXE).exists() or not PACK_LUA.exists():
        return
    OUT_SHOWCASE.mkdir(parents=True, exist_ok=True)
    tmp_dir = LAYERS_TMP / tag
    tmp_dir.mkdir(parents=True, exist_ok=True)
    paths = []
    for i, fr in enumerate(frames):
        p = tmp_dir / f"Composite_f{i:02d}.png"
        fr.save(p)
        paths.append(str(p))
    manifest = {
        "width": W,
        "height": H,
        "frames": len(frames),
        "duration_sec": frame_ms / 1000.0,
        "out_ase": str(OUT_SHOWCASE / f"ash_v3_{tag}.aseprite"),
        "layers": [{"name": "Ash", "files": paths}],
    }
    mp = tmp_dir / "manifest.json"
    mp.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    subprocess.run([ASEPRITE_EXE, "-b", "--script-param", f"manifest={mp}", "--script", str(PACK_LUA)], check=True)


def main():
    OUT_RIG.mkdir(parents=True, exist_ok=True)
    raw = Image.open(RAW_IDLE).convert("RGBA")
    parts = v2.extract_parts(raw)

    # 加载/构建高清手臂部件（平射瞄准 + 士兵76式冲刺斜抱！）与原画金属肩甲
    arm_pistol = arms.build_arm_pistol(parts, scale=0.084)
    pauldron = arms.extract_shoulder_pauldron(arm_pistol)
    arm_m4a1 = arms.build_arm_m4a1(pauldron)
    arm_m4a1_sprint = build_arm_m4a1_sprint(pauldron)
    arm_pistol_sprint = build_arm_pistol_sprint(arm_pistol, pauldron)
    arm_pistol.save(OUT_RIG / "arm_pistol.png")
    arm_m4a1.save(OUT_RIG / "arm_m4a1.png")
    arm_m4a1_sprint.save(OUT_RIG / "arm_m4a1_sprint.png")
    arm_pistol_sprint.save(OUT_RIG / "arm_pistol_sprint.png")

    # 1. Idle8
    idle_frames, idle_off, idle_rot = build_idle8(parts)
    save_sheet(idle_frames, OUT_RIG / "hero_body_idle8.png")
    save_sheet(idle_frames[:6], OUT_RIG / "hero_body_idle6.png")

    # 2. Run8 (Mixamo 真实动捕驱动 + 强化前倾 + 士兵76抱枪摆臂轨迹！)
    run_frames, run_aim_off, run_aim_rot, run_sp_off, run_sp_rot = build_run8_from_mocap(parts)
    save_sheet(run_frames, OUT_RIG / "hero_body_run8.png")

    # 3. RunStart2 & RunStop5 (5帧丝滑围巾回落！)
    start_frames, start_off, start_rot = build_run_start2(parts)
    save_sheet(start_frames, OUT_RIG / "hero_body_run_start2.png")

    stop_frames, stop_off, stop_rot = build_run_stop5(parts)
    save_sheet(stop_frames, OUT_RIG / "hero_body_run_stop5.png")

    # 4. 全身 6 帧正手斜下重斩 + 6 帧反手上撩连斩
    slash1_frames = build_slash_combo1_6f(parts, pauldron)
    save_sheet(slash1_frames, OUT_RIG / "hero_slash_combo1_6f.png")

    slash2_frames = build_slash_combo2_6f(parts, pauldron)
    save_sheet(slash2_frames, OUT_RIG / "hero_slash_combo2_6f.png")

    # 5. 受击 2 帧后仰
    hurt_frames, hurt_off, hurt_rot = build_hurt2(parts)
    save_sheet(hurt_frames, OUT_RIG / "hero_body_hurt2.png")

    # 6. 生成带士兵 76 抱枪冲刺的完整视觉质检接触表 & 4x 流畅 GIF！
    run_m4_sprint = overlay_gun_frames(run_frames, arm_m4a1_sprint, run_sp_off, run_sp_rot)
    idle_pistol = overlay_gun_frames(idle_frames, arm_pistol, idle_off, idle_rot)
    start_m4 = overlay_gun_frames(start_frames, arm_m4a1_sprint, start_off, start_rot)
    stop_m4 = overlay_gun_frames(stop_frames, arm_m4a1, stop_off, stop_rot)
    hurt_m4 = overlay_gun_frames(hurt_frames, arm_m4a1, hurt_off, hurt_rot)

    save_contact_and_gif("run8_m4a1", run_m4_sprint, [66] * 8, zoom=3)
    save_contact_and_gif("idle8_pistol", idle_pistol, [115] * 8, zoom=3)
    # 拼一段「待机 -> 起步2f -> 士兵76抱枪疾驰8fx2 -> 5帧丝滑急停甩围巾 -> 待机」总检视 GIF！
    flow_frames = idle_pistol[:2] + start_m4 + run_m4_sprint + run_m4_sprint + stop_m4 + idle_pistol[:3]
    flow_durs = [120, 120] + [48, 50] + [66] * 16 + [85, 78, 65, 58, 54] + [120, 120, 120]
    save_contact_and_gif("locomotion_flow", flow_frames, flow_durs, zoom=3)
    save_contact_and_gif("run_stop5", stop_m4, [85, 78, 65, 58, 54], zoom=3)
    save_contact_and_gif("run_transitions", start_m4 + stop_m4 + hurt_m4, [50, 50, 85, 78, 65, 58, 54, 80, 80], zoom=3)

    # 拼一段完整二段连斩接触表 & GIF
    slash_durs = [44, 52, 52, 54, 58, 62]
    save_contact_and_gif("slash_combo1", slash1_frames, slash_durs, zoom=3)
    save_contact_and_gif("slash_combo2", slash2_frames, slash_durs, zoom=3)
    combo_flow = slash1_frames[:4] + slash2_frames + idle_pistol[:2]
    combo_durs = [42, 50, 50, 44] + [40, 50, 50, 55, 60, 65] + [160, 160]
    save_contact_and_gif("slash_combo_flow", combo_flow, combo_durs, zoom=3)

    export_aseprite_from_frames("run8_mocap_sprint", run_m4_sprint, 66)
    export_aseprite_from_frames("run_stop5", stop_m4, 68)

    def fmt_arr(name, offs, rots):
        print(f"=== {name} ===")
        for (dx, dy), r in zip(offs, rots):
            print(f"    new({dx:+.2f}f, {dy:+.2f}f), // rot={r:+.2f}f")

    fmt_arr("Idle8ArmOffsets", idle_off, idle_rot)
    fmt_arr("Run8AimArmOffsets", run_aim_off, run_aim_rot)
    fmt_arr("Run8SprintArmOffsets", run_sp_off, run_sp_rot)
    fmt_arr("RunStartArmOffsets", start_off, start_rot)
    fmt_arr("RunStop5ArmOffsets", stop_off, stop_rot)
    fmt_arr("HurtArmOffsets", hurt_off, hurt_rot)
    print(f"[OK] All Ash v3.1 sprites saved -> {OUT_RIG}")
    print(f"[OK] All 4x previews & GIFs saved -> {OUT_PREVIEW}")


if __name__ == "__main__":
    main()
