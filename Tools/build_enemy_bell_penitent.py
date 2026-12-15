"""
EmberDown 奇异地狱怪 ①：吊钟苦刑徒 (bell_penitent)
严格对齐 COOP_BOARD.md Round 2 资产契约：
  - 单帧尺寸：112x96，角色水平居中 x=56，脚底对齐 y=82，默认面朝右
  - 实机缩放：0.86x（净高 ~52px，重装宗教怪诞压迫感！）
  - 视觉核心：无头颅，巨型裂纹青黑铸铁古钟倒扣罩住上半身 + 钟底暗红灼光探出干瘦苍白苦修四肢
             + 摇晃断铁链与暗血红祭幡 + 猩红熔铁撞钟大槌！
  - 5 套大开大合精灵表：
      1. bell_penitent_idle8.png    (8f, 115ms)
      2. bell_penitent_walk8.png    (8f, 105ms, 巨钟剧烈钟摆左右摇晃!)
      3. bell_penitent_attack14.png (14f, 58ms, F8 拎钟抡槌狠狠砸地 + 巨幅声波熔岩冲击环 Smear!)
      4. bell_penitent_hurt5.png    (5f, 55ms, 巨钟敲歪震颤 + 白闪)
      5. bell_penitent_death12.png  (12f, 62ms, 古钟轰然裂成两半向两侧翻倒 + 钟内血焰残魂冲天化灰!)
"""

from __future__ import annotations

import math
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
sys.path.insert(0, str(ROOT / "Tools"))
import enemy_art_lib as lib

OUT_DIR = ROOT / "Assets" / "Sprites" / "Enemies"
PREVIEW_DIR = ROOT / "Tools" / "raw_cache"
OUT_DIR.mkdir(parents=True, exist_ok=True)
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

W, H = 112, 96
CENTER_X = 56.0
GROUND_Y = 82.0

# 吊钟专属古铜黑铁微暖色调（仍严格归属血月暗黑冷铁体系，自带老旧圣堂古钟质感）
BELL_VOID = (20, 18, 28, 255)
BELL_DARK = (42, 40, 52, 255)
BELL_MID  = (72, 68, 82, 255)
BELL_HIGH = (114, 108, 122, 255)
BELL_RIM  = (156, 146, 152, 255)


def rot_pt(origin: tuple[float, float], dx: float, dy: float, angle_deg: float) -> tuple[float, float]:
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)
    return (origin[0] + dx * ca - dy * sa, origin[1] + dx * sa + dy * ca)


def solve_gaunt_leg(hip, thigh_deg: float, shin_deg: float, l1: float = 11.8, l2: float = 12.2):
    t = math.radians(thigh_deg)
    knee = (hip[0] + math.sin(t) * l1, hip[1] + math.cos(t) * l1)
    s = math.radians(shin_deg)
    ankle = (knee[0] + math.sin(s) * l2, knee[1] + math.cos(s) * l2)
    foot_f = (ankle[0] + 4.8, ankle[1] + 1.0)
    foot_b = (ankle[0] - 2.2, ankle[1] + 1.0)
    return knee, ankle, foot_b, foot_f


def draw_gaunt_leg(canvas: Image.Image, hip, knee, foot_b, foot_f, is_back: bool = False):
    """细长诡异的苦修骸骨腿 + 缠腿血布 + 沉重脚镣铁环！"""
    if is_back:
        cd, cm, ch = lib.IRON_VOID, lib.BONE_DARK, lib.BONE_DARK
    else:
        cd, cm, ch = lib.BONE_DARK, lib.BONE_MID, lib.BONE_HIGH

    ankle = ((foot_b[0] + foot_f[0]) * 0.38, foot_b[1] - 1.0)
    lib.draw_shaded_capsule(canvas, hip, knee, 2.2, 1.7, cd, cm, ch, outline=True)
    lib.draw_shaded_capsule(canvas, knee, ankle, 1.7, 1.4, cd, cm, ch, outline=True)

    # 膝盖缠绕一圈暗血布条与小腿脚镣
    d = ImageDraw.Draw(canvas)
    d.line([(knee[0] - 2, knee[1]), (knee[0] + 2, knee[1] + 1)], fill=lib.CLOTH_MID if not is_back else lib.CLOTH_VOID, width=2)
    d.line([(ankle[0] - 2, ankle[1] - 1), (ankle[0] + 2, ankle[1] - 1)], fill=lib.IRON_HIGH if not is_back else lib.IRON_DARK, width=2)

    # 赤骨枯爪足 / 铁绑鞋
    foot = [(foot_b[0], foot_b[1] - 1.6), (ankle[0] + 2.0, ankle[1] - 1.0), (foot_f[0], foot_f[1] + 0.5), (foot_b[0], foot_b[1] + 0.6)]
    lib.draw_shaded_poly(canvas, foot, lib.IRON_VOID, cd, cm, None if is_back else ch, outline=True)


def draw_gaunt_arm(canvas: Image.Image, shoulder, hand, bend: float = 5.0, is_back: bool = False):
    mx, my = (shoulder[0] + hand[0]) * 0.5, (shoulder[1] + hand[1]) * 0.5
    vx, vy = hand[0] - shoulder[0], hand[1] - shoulder[1]
    dist = max(1e-4, math.hypot(vx, vy))
    nx, ny = -vy / dist, vx / dist
    elbow = (mx + nx * bend, my + ny * bend)

    if is_back:
        cd, cm, ch = lib.IRON_VOID, lib.BONE_DARK, lib.BONE_DARK
    else:
        cd, cm, ch = lib.BONE_DARK, lib.BONE_MID, lib.BONE_HIGH

    lib.draw_shaded_capsule(canvas, shoulder, elbow, 1.8, 1.4, cd, cm, ch, outline=True)
    lib.draw_shaded_capsule(canvas, elbow, hand, 1.6, 1.4, cd, cm, ch, outline=True)
    # 腕部黑铁镣铐
    hx, hy = int(round(hand[0])), int(round(hand[1]))
    d = ImageDraw.Draw(canvas)
    d.rectangle([(hx - 2, hy - 2), (hx + 2, hy + 2)], fill=lib.IRON_MID if not is_back else lib.IRON_DARK, outline=lib.OUTLINE)


def draw_bell_mallet(canvas: Image.Image, grip, angle_deg: float, charge: float = 0.0):
    """绘制猩红熔铁撞钟大槌（34px 粗长铁柄 + 灼热铆钉八角巨锤头）。"""
    rad = math.radians(angle_deg)
    ux, uy = math.cos(rad), math.sin(rad)
    nx, ny = -uy, ux

    tail = (grip[0] - ux * 8.5, grip[1] - uy * 8.5)
    head_c = (grip[0] + ux * 24.5, grip[1] + uy * 24.5)
    lib.draw_shaded_capsule(canvas, tail, head_c, 1.5, 1.7, lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID, outline=True)

    # 巨型八角撞钟重锤头（带灼热熔岩裂纹）
    hl = 6.2   # 沿柄长半径
    hw = 5.6   # 锤宽半径
    pts = [
        (head_c[0] - ux * hl + nx * hw * 0.72, head_c[1] - uy * hl + ny * hw * 0.72),
        (head_c[0] + ux * hl * 0.85 + nx * hw, head_c[1] + uy * hl * 0.85 + ny * hw),
        (head_c[0] + ux * (hl + 2.2) + nx * hw * 0.55, head_c[1] + uy * (hl + 2.2) + ny * hw * 0.55),
        (head_c[0] + ux * (hl + 2.2) - nx * hw * 0.55, head_c[1] + uy * (hl + 2.2) - ny * hw * 0.55),
        (head_c[0] + ux * hl * 0.85 - nx * hw, head_c[1] + uy * hl * 0.85 - ny * hw),
        (head_c[0] - ux * hl - nx * hw * 0.72, head_c[1] - uy * hl - ny * hw * 0.72),
    ]
    if charge > 0.65:
        cd, cm, ch, cs = lib.EMBER_DEEP, lib.EMBER_RED, lib.EMBER_ORANGE, lib.EMBER_WHITE
    elif charge > 0.25:
        cd, cm, ch, cs = lib.IRON_DARK, lib.EMBER_DEEP, lib.EMBER_RED, lib.EMBER_GOLD
    else:
        cd, cm, ch, cs = lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID, lib.IRON_HIGH

    lib.draw_shaded_poly(canvas, pts, cd, cm, ch, cs, outline=True)

    # 锤面灼红铁芯纹
    d = ImageDraw.Draw(canvas)
    c_col = lib.EMBER_WHITE if charge > 0.7 else (lib.EMBER_GOLD if charge > 0.35 else lib.EMBER_RED)
    d.line(
        [(head_c[0] + ux * 1.0 + nx * 2.8, head_c[1] + uy * 1.0 + ny * 2.8),
         (head_c[0] + ux * 1.0 - nx * 2.8, head_c[1] + uy * 1.0 - ny * 2.8)],
        fill=c_col, width=2 if charge > 0.5 else 1
    )


def draw_giant_iron_bell(
    canvas: Image.Image,
    pivot: tuple[float, float],
    bell_tilt_deg: float,
    glow: float = 0.35,
    chain_swing: float = 0.0,
    split_gap: float = 0.0,
):
    """
    核心怪诞招牌：罩住整个上半身的巨型铸铁裂纹古钟！
    - pivot 位于古钟内顶中心（约胸口上方）；
    - split_gap > 0 时用于死亡动画把巨钟裂成左右两半向外翻倒！
    """
    def rp(dx: float, dy: float, extra_rot: float = 0.0, shift_x: float = 0.0, shift_y: float = 0.0):
        px, py = rot_pt(pivot, dx, dy, bell_tilt_deg + extra_rot)
        return (px + shift_x, py + shift_y)

    # 钟口底部灼热红黑内腔（仰起或裂开时清晰露出滚烫血光！）
    if split_gap <= 0.1:
        cavity = [rp(-13.5, 11.0), rp(13.5, 11.0), rp(11.0, 15.8), rp(-11.0, 15.8)]
        cav_col = lib.EMBER_ORANGE if glow > 0.75 else (lib.EMBER_RED if glow > 0.45 else lib.EMBER_DEEP)
        d = ImageDraw.Draw(canvas)
        d.polygon([(round(x), round(y)) for x, y in cavity], fill=cav_col, outline=lib.OUTLINE)
        # 悬垂钟舌（滚烫红铁锤珠）
        clapper_top = rp(0.0, 9.0)
        clapper_bot = rp(chain_swing * 0.45, 16.5)
        d.line([clapper_top, clapper_bot], fill=lib.OUTLINE, width=2)
        cx, cy = int(round(clapper_bot[0])), int(round(clapper_bot[1]))
        d.ellipse([(cx - 2, cy - 2), (cx + 2, cy + 2)], fill=lib.EMBER_GOLD if glow > 0.6 else lib.EMBER_RED, outline=lib.OUTLINE)

        # 完整巨型古钟钟体（上窄圆冠、中腰微收、底部宽阔厚重翻唇！）
        bell_poly = [
            rp(-5.5, -18.5),
            rp(5.5, -18.5),
            rp(9.2, -13.5),
            rp(11.0, -2.5),
            rp(13.2, 6.0),
            rp(16.2, 11.2),   # 宽厚翻唇右缘
            rp(14.5, 13.4),
            rp(-14.5, 13.4),
            rp(-16.2, 11.2),  # 宽厚翻唇左缘
            rp(-13.2, 6.0),
            rp(-11.0, -2.5),
            rp(-9.2, -13.5),
        ]
        lib.draw_shaded_poly(canvas, bell_poly, BELL_VOID, BELL_DARK, BELL_MID, BELL_RIM, light_dir=(-0.58, -0.81), outline=True)

        # 顶上铸铁吊耳环 + 甩动断铁链
        lug = [rp(-4.2, -18.2), rp(-3.2, -23.0), rp(3.2, -23.0), rp(4.2, -18.2)]
        lib.draw_shaded_poly(canvas, lug, BELL_VOID, BELL_DARK, BELL_HIGH, BELL_RIM, outline=True)
        d = ImageDraw.Draw(canvas)
        # 镂空耳环孔
        hole = rp(0.0, -20.6)
        d.rectangle([(round(hole[0] - 1), round(hole[1] - 1)), (round(hole[0] + 1), round(hole[1] + 1))], fill=lib.OUTLINE)

        # 古钟横箍加强筋与冷铁反光带
        d.line([rp(-10.8, -3.0), rp(10.8, -3.0)], fill=BELL_VOID, width=2)
        d.line([rp(-10.6, -4.0), rp(10.6, -4.0)], fill=BELL_HIGH, width=1)
        d.line([rp(-13.8, 8.8), rp(13.8, 8.8)], fill=BELL_VOID, width=2)
        d.line([rp(-13.5, 7.8), rp(13.5, 7.8)], fill=BELL_RIM, width=1)

        # 标志性怪诞大裂纹 + 内部渗出炽红/白金余烬圣光（钟脸上的“猩红哭裂瞳缝”！）
        crack_col = lib.EMBER_WHITE if glow > 0.85 else (lib.EMBER_GOLD if glow > 0.55 else lib.EMBER_RED)
        crack_pts = [rp(3.2, -11.5), rp(5.0, -5.0), rp(2.5, 0.5), rp(5.8, 6.2), rp(4.2, 12.2)]
        for k in range(len(crack_pts) - 1):
            d.line([crack_pts[k], crack_pts[k + 1]], fill=lib.OUTLINE, width=3)
        for k in range(len(crack_pts) - 1):
            d.line([crack_pts[k], crack_pts[k + 1]], fill=crack_col, width=1)

        # 左侧次裂纹 + 十字暗刻圣痕
        d.line([rp(-4.8, -7.0), rp(-4.8, 3.0)], fill=BELL_VOID, width=2)
        d.line([rp(-7.4, -3.0), rp(-2.2, -3.0)], fill=BELL_VOID, width=2)
        if glow > 0.5:
            d.point((round(rp(4.4, -2.0)[0]), round(rp(4.4, -2.0)[1])), fill=lib.EMBER_WHITE)

        # 从钟顶吊环甩出的断链条（随钟摆甩动！）
        ch_ctrl = [
            rp(-2.5, -22.2),
            rp(-9.0 + chain_swing * 0.4, -18.0),
            rp(-15.5 + chain_swing * 0.9, -10.5),
            rp(-18.0 + chain_swing * 1.2, -2.0),
        ]
        ch_pts = lib.sample_bezier(ch_ctrl, 9)
        for k in range(len(ch_pts) - 1):
            col_c = lib.IRON_HIGH if k % 2 == 0 else lib.IRON_DARK
            d.line([ch_pts[k], ch_pts[k + 1]], fill=lib.OUTLINE, width=3)
            d.line([ch_pts[k], ch_pts[k + 1]], fill=col_c, width=1)
    else:
        # 死亡演出：古钟沿裂纹轰然劈成左半壳与右半壳，向两侧翻滚倒开！
        left_half = [
            rp(-5.5, -18.5, -split_gap * 2.2, -split_gap * 0.9, split_gap * 0.5),
            rp(1.5, -18.5, -split_gap * 2.2, -split_gap * 0.9, split_gap * 0.5),
            rp(3.2, -5.0, -split_gap * 2.2, -split_gap * 0.9, split_gap * 0.5),
            rp(1.5, 13.4, -split_gap * 2.2, -split_gap * 0.9, split_gap * 0.5),
            rp(-15.0, 13.4, -split_gap * 2.2, -split_gap * 0.9, split_gap * 0.5),
            rp(-16.2, 11.2, -split_gap * 2.2, -split_gap * 0.9, split_gap * 0.5),
            rp(-11.0, -2.5, -split_gap * 2.2, -split_gap * 0.9, split_gap * 0.5),
        ]
        right_half = [
            rp(2.0, -18.5, split_gap * 2.4, split_gap * 0.95, split_gap * 0.55),
            rp(5.5, -18.5, split_gap * 2.4, split_gap * 0.95, split_gap * 0.55),
            rp(11.0, -2.5, split_gap * 2.4, split_gap * 0.95, split_gap * 0.55),
            rp(16.2, 11.2, split_gap * 2.4, split_gap * 0.95, split_gap * 0.55),
            rp(14.5, 13.4, split_gap * 2.4, split_gap * 0.95, split_gap * 0.55),
            rp(2.5, 13.4, split_gap * 2.4, split_gap * 0.95, split_gap * 0.55),
            rp(4.2, -5.0, split_gap * 2.4, split_gap * 0.95, split_gap * 0.55),
        ]
        lib.draw_shaded_poly(canvas, left_half, BELL_VOID, BELL_DARK, BELL_MID, BELL_RIM, outline=True)
        lib.draw_shaded_poly(canvas, right_half, BELL_VOID, BELL_DARK, BELL_MID, BELL_RIM, outline=True)


def draw_shockwave_ring(w: int, h: int, cx: float, cy: float, rx: float, ry: float, intensity: float = 1.0) -> Image.Image:
    """绘制古钟砸地瞬间贴地炸开的巨幅猩红/炽金/白金古钟声波冲击环！"""
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.sqrt(((xx - cx) / max(1.0, rx)) ** 2 + ((yy - cy) / max(1.0, ry)) ** 2)

    if intensity >= 0.85:
        arr[(d >= 0.58) & (d <= 1.06)] = lib.EMBER_DEEP
        arr[(d >= 0.66) & (d <= 0.98)] = lib.EMBER_RED
        arr[(d >= 0.74) & (d <= 0.91)] = lib.EMBER_ORANGE
        arr[(d >= 0.79) & (d <= 0.86)] = lib.EMBER_WHITE
        # 地面冲击爆点白金中心
        c_hit = np.sqrt(((xx - cx) / 14.0) ** 2 + ((yy - cy) / 7.0) ** 2)
        arr[c_hit <= 1.0] = lib.EMBER_GOLD
        arr[c_hit <= 0.55] = lib.EMBER_WHITE
    else:
        arr[(d >= 0.76) & (d <= 1.04)] = lib.EMBER_DEEP
        arr[(d >= 0.82) & (d <= 0.96)] = lib.EMBER_RED
        arr[(d >= 0.86) & (d <= 0.91)] = lib.EMBER_ORANGE

    # 向上溅射声波碎石火星柱
    rng = np.random.default_rng(int(rx * 10))
    for k in range(18 if intensity >= 0.85 else 9):
        ang = float(rng.uniform(-math.pi, 0.0))
        rad_m = float(rng.uniform(0.3, 1.15))
        sx = int(round(cx + math.cos(ang) * rx * rad_m))
        sy = int(round(cy + math.sin(ang) * ry * 2.2 * rad_m - rng.uniform(1.0, 9.0)))
        if 1 <= sx < w - 1 and 1 <= sy < h - 1:
            arr[sy, sx] = lib.EMBER_WHITE if (intensity >= 0.85 and k % 3 == 0) else (lib.EMBER_GOLD if k % 2 == 0 else lib.EMBER_RED)

    return Image.fromarray(arr, "RGBA")


def render_bell_pose(
    *,
    hip_dx: float = 0.0,
    hip_dy: float = 0.0,
    lean_deg: float = 6.0,
    bell_extra_tilt: float = 0.0,
    l_thigh: float = 14.0,
    l_shin: float = -4.0,
    r_thigh: float = -12.0,
    r_shin: float = -12.0,
    front_is_left: bool = True,
    grip_rel: tuple[float, float] = (10.0, 12.0),
    mallet_angle_deg: float = 38.0,
    charge: float = 0.2,
    cloak_phase: float = 0.0,
    chain_swing: float = 0.0,
    split_gap: float = 0.0,
    smear_cfg: dict | None = None,
    shockwave_cfg: tuple[float, float, float, float, float] | None = None,
) -> Image.Image:
    base_hip = (CENTER_X + hip_dx, 56.0 + hip_dy)
    lk, la, lfb, lff = solve_gaunt_leg((base_hip[0] + 1.8, base_hip[1]), l_thigh, l_shin)
    rk, ra, rfb, rff = solve_gaunt_leg((base_hip[0] - 1.8, base_hip[1]), r_thigh, r_shin)

    max_y = max(lfb[1], lff[1], rfb[1], rff[1]) + 0.6
    dy_fix = GROUND_Y - max_y
    base_hip = (base_hip[0], base_hip[1] + dy_fix)
    lk, la, lfb, lff = solve_gaunt_leg((base_hip[0] + 1.8, base_hip[1]), l_thigh, l_shin)
    rk, ra, rfb, rff = solve_gaunt_leg((base_hip[0] - 1.8, base_hip[1]), r_thigh, r_shin)

    lean_rad = math.radians(lean_deg)
    bell_pivot = (base_hip[0] + math.sin(lean_rad) * 18.0, base_hip[1] - math.cos(lean_rad) * 18.0)
    sh_front = (bell_pivot[0] - 3.5, bell_pivot[1] + 9.0)
    sh_back = (bell_pivot[0] + 5.5, bell_pivot[1] + 8.5)
    grip = (bell_pivot[0] + grip_rel[0], bell_pivot[1] + grip_rel[1])
    rad_m = math.radians(mallet_angle_deg)
    back_hand = (grip[0] - math.cos(rad_m) * 4.5, grip[1] - math.sin(rad_m) * 4.5)

    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # 1. 贴地声波底层（若处于砸地爆发帧）
    if shockwave_cfg is not None:
        sw_layer = draw_shockwave_ring(W, H, *shockwave_cfg)
        canvas = Image.alpha_composite(canvas, sw_layer)

    # 2. 钟底垂落的暗血红苦修残幡
    lib.draw_tattered_cloak(
        canvas,
        shoulder=(bell_pivot[0] - 6.0, bell_pivot[1] + 8.5),
        back_reach=14.0,
        drop=19.0,
        phase=cloak_phase,
        wave_amp=2.8,
        swing_x=chain_swing * 0.5,
    )

    # 3. 后腿 + 后臂
    if front_is_left:
        draw_gaunt_leg(canvas, (base_hip[0] - 1.8, base_hip[1]), rk, rfb, rff, is_back=True)
    else:
        draw_gaunt_leg(canvas, (base_hip[0] + 1.8, base_hip[1]), lk, lfb, lff, is_back=True)
    draw_gaunt_arm(canvas, sh_back, back_hand, bend=4.0, is_back=True)

    # 4. 纤细暗血布腰带 + 骨脊腰腹（探出巨钟下沿）
    waist = [
        (base_hip[0] - 4.5, base_hip[1] - 4.0),
        (base_hip[0] + 4.5, base_hip[1] - 4.0),
        (base_hip[0] + 5.0, base_hip[1] + 6.5),
        (base_hip[0] + 0.5, base_hip[1] + 4.2),
        (base_hip[0] - 4.2, base_hip[1] + 7.2),
    ]
    lib.draw_shaded_poly(canvas, waist, lib.CLOTH_VOID, lib.CLOTH_DARK, lib.CLOTH_MID, lib.CLOTH_HIGH, outline=True)

    # 5. 前腿
    if front_is_left:
        draw_gaunt_leg(canvas, (base_hip[0] + 1.8, base_hip[1]), lk, lfb, lff, is_back=False)
    else:
        draw_gaunt_leg(canvas, (base_hip[0] - 1.8, base_hip[1]), rk, rfb, rff, is_back=False)

    # 6. 核心巨型裂纹铸铁古钟（罩住整个上半身！）
    draw_giant_iron_bell(
        canvas,
        bell_pivot,
        bell_tilt_deg=lean_deg * 0.9 + bell_extra_tilt,
        glow=charge,
        chain_swing=chain_swing,
        split_gap=split_gap,
    )

    # 7. 猩红熔铁撞钟大槌 + 前臂
    if split_gap <= 0.1:
        draw_bell_mallet(canvas, grip, mallet_angle_deg, charge=charge)
        draw_gaunt_arm(canvas, sh_front, grip, bend=5.0, is_back=False)

    canvas = lib.add_solid_outline(canvas, lib.OUTLINE, skip_bright_glow=True)

    # 8. 砸地挥槌巨幅 Smear 弧光
    if smear_cfg is not None:
        smear = lib.draw_crescent_smear(W, H, **smear_cfg)
        canvas = Image.alpha_composite(canvas, smear)

    return canvas


def pack_strip(frames: list[Image.Image], path: Path):
    sheet = Image.new("RGBA", (W * len(frames), H), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        sheet.paste(fr, (i * W, 0), fr)
    sheet.save(path)


def build_idle8() -> list[Image.Image]:
    frames = []
    for i in range(8):
        ph = (i / 8.0) * math.tau
        s = math.sin(ph)
        fr = render_bell_pose(
            hip_dy=s * 0.8,
            lean_deg=5.0 + s * 2.5,
            bell_extra_tilt=s * 5.0,
            grip_rel=(10.5 + s * 0.8, 12.0 + s * 0.8),
            mallet_angle_deg=34.0 + s * 3.0,
            charge=0.25 + 0.15 * (0.5 + 0.5 * s),
            cloak_phase=ph,
            chain_swing=-s * 3.5,
        )
        frames.append(fr)
    return frames


def build_walk8() -> list[Image.Image]:
    """沉重步伐 + 巨钟夸张左右大摆动（±13°）+ 断铁链飞甩！"""
    mocap = lib.load_mixamo_walk_angles(8)
    frames = []
    for i, m in enumerate(mocap):
        ph = (i / 8.0) * math.tau
        swing = math.sin(ph)
        fr = render_bell_pose(
            hip_dy=m["hip_bob"] * 0.55,
            lean_deg=9.0 + swing * 3.5,
            bell_extra_tilt=swing * 12.5,
            l_thigh=m["l_thigh"] * 0.88,
            l_shin=m["l_shin"] * 0.85,
            r_thigh=m["r_thigh"] * 0.88,
            r_shin=m["r_shin"] * 0.85,
            front_is_left=m["front_is_left"],
            grip_rel=(10.0 + swing * 2.2, 13.0 + abs(swing) * 1.2),
            mallet_angle_deg=40.0 - swing * 8.0,
            charge=0.35,
            cloak_phase=ph,
            chain_swing=-swing * 8.0,
        )
        frames.append(fr)
    return frames


def build_attack14() -> list[Image.Image]:
    """
    14 帧极度大开大合「仰钟抡槌狠狠砸地 + 巨幅声波熔岩冲击环 Smear」：
      - F0..F3 : 剧烈反弓后仰，把重槌与巨钟高高掀仰蓄势！
      - F4..F7 : 满蓄力过载定格（古钟裂纹暴亮白金红光、撞槌烧红！）
      - F8     : ★★★ 砸地爆发帧！整口巨钟 + 大槌狠狠砸穿地面 + 巨幅砸地 Smear + 贴地双层古钟声波冲击环！
      - F9     : 冲击波扩散、钟体剧烈震颤
      - F10..F13: 沉重拔槌起身、古钟回摆归位
    """
    specs = [
        # (hdx, hdy, lean, btilt, lth, lsh, rth, rsh, grip, mang, chg, chsw, smear, shock)
        (-1.5, 0.5, 0.0, -6.0, 16, -8, -14, -14, (8.0, 5.0), -10.0, 0.35, -3.0, None, None),
        (-3.5, 1.0, -10.0, -14.0, 14, -10, -20, -24, (3.0, -6.0), -68.0, 0.50, -7.0, None, None),
        (-5.5, 1.5, -18.0, -20.0, 10, -12, -26, -32, (-4.0, -14.0), -118.0, 0.65, -11.0, None, None),
        (-7.0, 2.0, -23.0, -24.0, 8, -14, -28, -36, (-9.0, -16.5), -138.0, 0.78, -13.0, None, None),
        (-7.8, 2.2, -26.0, -26.0, 7, -16, -30, -38, (-11.0, -16.8), -145.0, 0.88, -14.5, None, None),
        (-8.2, 2.4, -27.0, -27.0, 6, -16, -31, -40, (-12.0, -16.2), -150.0, 0.96, -15.0, None, None),
        (-7.6, 2.4, -25.0, -25.0, 8, -15, -30, -38, (-10.5, -16.5), -144.0, 1.00, -14.0, None, None),
        (-2.0, 1.5, -4.0, -8.0, 20, -10, -24, -28, (2.0, -12.0), -95.0, 1.00, -6.0, None, None),
        # F8 ★★★ 巨钟大槌砸地爆发帧！
        (7.5, 6.5, 34.0, 22.0, 38, -22, -32, -46, (16.5, 18.0), 32.0, 1.00, 14.0, {
            "center": (62.0, 52.0),
            "rx": 42.0,
            "ry": 36.0,
            "start_deg": -146.0,
            "end_deg": 42.0,
            "max_thickness": 16.0,
            "peak_t": 0.78,
            "fade_level": 1.0,
            "seed": 111,
        }, (72.0, 82.0, 30.0, 9.5, 1.0)),
        # F9: 贴地声波扩大扩散 + 残弧（右缘 72+37=109 < 112，绝不裁边！）
        (8.0, 7.0, 36.0, 24.0, 40, -24, -34, -48, (17.5, 19.5), 38.0, 0.72, 16.0, {
            "center": (64.0, 54.0),
            "rx": 41.0,
            "ry": 35.0,
            "start_deg": -102.0,
            "end_deg": 46.0,
            "max_thickness": 9.5,
            "peak_t": 0.84,
            "fade_level": 0.55,
            "seed": 112,
        }, (72.0, 82.0, 37.0, 11.5, 0.55)),
        # F10..F13: 拔槌起身，古钟余震摆动回位
        (6.0, 4.8, 26.0, 16.0, 32, -16, -26, -36, (15.0, 17.0), 38.0, 0.45, 9.0, None, None),
        (3.5, 2.5, 15.0, 6.0, 24, -10, -18, -24, (13.0, 15.0), 36.0, 0.30, 3.0, None, None),
        (1.5, 1.0, 8.0, -3.0, 18, -6, -14, -16, (11.5, 13.2), 35.0, 0.24, -2.0, None, None),
        (0.4, 0.2, 5.5, 1.5, 15, -4, -12, -13, (10.8, 12.4), 34.5, 0.22, 0.5, None, None),
    ]
    frames = []
    for idx, sp in enumerate(specs):
        (hdx, hdy, lean, bt, lth, lsh, rth, rsh, gr, ma, chg, csw, sm, sh) = sp
        frames.append(render_bell_pose(
            hip_dx=hdx, hip_dy=hdy, lean_deg=lean, bell_extra_tilt=bt,
            l_thigh=lth, l_shin=lsh, r_thigh=rth, r_shin=rsh,
            grip_rel=gr, mallet_angle_deg=ma, charge=chg,
            cloak_phase=idx * 0.45, chain_swing=csw,
            smear_cfg=sm, shockwave_cfg=sh,
        ))
    return frames


def build_hurt5() -> list[Image.Image]:
    """巨钟被敲歪猛震 + 闪白痛击反馈。"""
    poses = [
        render_bell_pose(hip_dx=-2.5, lean_deg=-8.0, bell_extra_tilt=-16.0, l_thigh=20, l_shin=-10, r_thigh=-18, r_shin=-22, chain_swing=-10.0, charge=0.75),
        render_bell_pose(hip_dx=-4.5, lean_deg=-14.0, bell_extra_tilt=-24.0, l_thigh=24, l_shin=-14, r_thigh=-22, r_shin=-26, chain_swing=-14.0, charge=1.0),
        render_bell_pose(hip_dx=-3.5, lean_deg=-10.0, bell_extra_tilt=-14.0, l_thigh=22, l_shin=-12, r_thigh=-20, r_shin=-24, chain_swing=-8.0, charge=0.7),
        render_bell_pose(hip_dx=-1.5, lean_deg=-2.0, bell_extra_tilt=6.0, l_thigh=17, l_shin=-7, r_thigh=-15, r_shin=-17, chain_swing=4.0, charge=0.4),
        render_bell_pose(hip_dx=-0.3, lean_deg=4.0, bell_extra_tilt=-2.0, l_thigh=15, l_shin=-5, r_thigh=-13, r_shin=-13, chain_swing=-1.0, charge=0.3),
    ]
    poses[1] = lib.apply_hurt_flash(poses[1], "white")
    poses[2] = lib.apply_hurt_flash(poses[2], "crimson")
    return poses


def build_death12() -> list[Image.Image]:
    """12 帧史诗死亡：巨铁古钟裂成两半向两侧翻滚砸落 + 钟内囚禁的血焰残魂冲天化灰消散！"""
    p0 = render_bell_pose(hip_dx=-2.0, lean_deg=-12.0, bell_extra_tilt=-14.0, charge=0.95, chain_swing=-10.0)
    p1 = render_bell_pose(hip_dx=-2.5, hip_dy=1.0, lean_deg=-8.0, bell_extra_tilt=-6.0, charge=1.0, split_gap=2.0)
    p2 = render_bell_pose(hip_dx=-1.0, hip_dy=3.5, lean_deg=12.0, bell_extra_tilt=4.0, l_thigh=32, l_shin=-34, r_thigh=-24, r_shin=-42, charge=1.0, split_gap=7.5)
    # 在 p2 裂开的巨钟中央注入扭曲涌升的血焰残魂光柱（有机火焰舌形，绝不呆板菱形！）
    d = ImageDraw.Draw(p2)
    soul = [(50, 56), (62, 56), (65, 44), (60, 34), (63, 25), (56, 14), (52, 24), (47, 29), (51, 40)]
    d.polygon(soul, fill=lib.EMBER_RED)
    soul_mid = [(52, 54), (60, 54), (61, 42), (57, 32), (59, 23), (56, 18), (52, 32), (51, 43)]
    d.polygon(soul_mid, fill=lib.EMBER_ORANGE)
    soul_core = [(54, 51), (58, 51), (59, 39), (56, 25), (53, 39)]
    d.polygon(soul_core, fill=lib.EMBER_GOLD)
    d.line([(56, 48), (55, 34), (57, 26)], fill=lib.EMBER_WHITE, width=2)

    return lib.make_ash_dissolve_frames([p0, p1, p2], n_dissolve_frames=9, seed=409)


def build_preview(idle, walk, attack, hurt, death):
    road = Image.open(ROOT / "Assets" / "Sprites" / "Environment" / "Cemetery" / "road_25d_tile.png").convert("RGBA")
    ash_f0 = Image.open(ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle8.png").convert("RGBA").crop((0, 0, 96, 96))
    cw, ch = 512, 310
    canvas = Image.new("RGBA", (cw, ch), (18, 15, 24, 255))
    canvas.paste(road.crop((0, 0, cw, 232)), (0, 0))
    canvas.paste(road.crop((0, 120, cw, 198)), (0, 232))
    draw = ImageDraw.Draw(canvas)
    rows_y = [94, 198, 296]
    for ry in rows_y:
        draw.line([(0, ry), (cw, ry)], fill=(255, 220, 120, 75))

    def paste_s(im, scale, foot_y, x_center, floor_y):
        nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
        s = im.resize((nw, nh), Image.NEAREST)
        canvas.paste(s, (x_center - nw // 2, floor_y - round(foot_y * scale)), s)

    # Row 1: Ash标尺 + Idle + Walk左倾 + Walk右倾 + Hurt白闪
    paste_s(ash_f0, 0.62, 90, 44, rows_y[0])
    paste_s(idle[0], 0.86, 82, 132, rows_y[0])
    paste_s(walk[1], 0.86, 82, 234, rows_y[0])
    paste_s(walk[5], 0.86, 82, 336, rows_y[0])
    paste_s(hurt[1], 0.86, 82, 442, rows_y[0])

    # Row 2: Attack F2(仰钟) | F5(满蓄力) | F8(砸地声波Smear!) | F9(扩散余震) | F11(拔槌起身)
    for k, fi in enumerate((2, 5, 8, 9, 11)):
        paste_s(attack[fi], 0.86, 82, 56 + k * 100, rows_y[1])

    # Row 3: Death F1(白闪) | F2(裂钟冲天血魂!) | F4 | F6 | F8(化灰)
    for k, fi in enumerate((1, 2, 4, 6, 8)):
        paste_s(death[fi], 0.86, 82, 56 + k * 100, rows_y[2])

    out_prev = PREVIEW_DIR / "bell_penitent_qa_3x.png"
    canvas.resize((cw * 3, ch * 3), Image.NEAREST).save(out_prev)
    print("OK! QA preview saved:", out_prev)


def main():
    idle = build_idle8()
    walk = build_walk8()
    attack = build_attack14()
    hurt = build_hurt5()
    death = build_death12()

    pack_strip(idle, OUT_DIR / "bell_penitent_idle8.png")
    pack_strip(walk, OUT_DIR / "bell_penitent_walk8.png")
    pack_strip(attack, OUT_DIR / "bell_penitent_attack14.png")
    pack_strip(hurt, OUT_DIR / "bell_penitent_hurt5.png")
    pack_strip(death, OUT_DIR / "bell_penitent_death12.png")
    build_preview(idle, walk, attack, hurt, death)
    print("OK! Built 5 Bell Penitent sheets.")


if __name__ == "__main__":
    main()
