"""
EmberDown 奇异地狱怪 ②：衔火殉道笼 (cinder_cage)
严格对齐 COOP_BOARD.md Round 2 资产契约：
  - 单帧尺寸：96x88，角色水平居中 x=48，脚底对齐 y=72，默认面朝右
  - 实机缩放：0.92x（低矮宽幅 ~38px 非人形四足刑具，剪影辨识度拉满！）
  - 视觉核心：四条细长多节蛛形铁骨长足 + 背负黑铁尖刺铁处女囚笼 + 笼内剧烈搏动的白金猩红痛苦火心
             + 3 只从铁栅缝隙拼命向外抓挠的苍骨枯手！
  - 5 套大开大合精灵表：
      1. cinder_cage_idle8.png    (8f, 95ms, 火心急促脉动 + 枯手疯抓 + 蛛足微蹲)
      2. cinder_cage_walk8.png    (8f, 68ms, 四足蛛形高速交错狂奔!)
      3. cinder_cage_attack12.png (12f, 54ms, F5~F7 腾空猛扑 -> F8 铁笼重砸地面爆开炽焰热浪 Smear!)
      4. cinder_cage_hurt5.png    (5f, 50ms)
      5. cinder_cage_death14.png  (14f, 52ms, F0~F4 撑裂蓄压 -> F5 铁笼炸碎超大血月炽金殉爆冲击波!)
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

W, H = 96, 88
CENTER_X = 48.0
GROUND_Y = 72.0


def rot_pt(origin: tuple[float, float], dx: float, dy: float, deg: float) -> tuple[float, float]:
    r = math.radians(deg)
    ca, sa = math.cos(r), math.sin(r)
    return (origin[0] + dx * ca - dy * sa, origin[1] + dx * sa + dy * ca)


def draw_spider_leg(
    canvas: Image.Image,
    socket: tuple[float, float],
    knee: tuple[float, float],
    tip: tuple[float, float],
    is_back: bool = False,
):
    """绘制尖锐多节蛛形铁骨长足（高拱铁节膝盖 + 尖镰铁爪足尖）。"""
    if is_back:
        cd, cm, ch = lib.IRON_VOID, lib.IRON_VOID, lib.IRON_DARK
    else:
        cd, cm, ch = lib.IRON_VOID, lib.IRON_DARK, lib.IRON_HIGH

    lib.draw_shaded_capsule(canvas, socket, knee, 1.9, 1.6, cd, cm, ch, outline=True)
    lib.draw_shaded_capsule(canvas, knee, tip, 1.8, 0.85, cd, cm, lib.IRON_SPEC if not is_back else ch, outline=True)

    # 膝关节尖刺凸起
    kx, ky = knee
    sp = [(kx - 1.5, ky), (kx, ky - 3.6), (kx + 1.8, ky + 0.5)]
    lib.draw_shaded_poly(canvas, sp, cd, cm, ch, None if is_back else lib.IRON_SPEC, outline=True)


def draw_reaching_hand(canvas: Image.Image, wrist: tuple[float, float], dir_deg: float, spread: float = 1.0, is_back: bool = False):
    """从铁笼缝隙疯狂向外探出抓挠的焦骨枯手！"""
    rad = math.radians(dir_deg)
    ux, uy = math.cos(rad), math.sin(rad)
    nx, ny = -uy, ux

    palm = (wrist[0] + ux * 7.2, wrist[1] + uy * 7.2)
    cd, cm, ch = (lib.IRON_VOID, lib.BONE_DARK, lib.BONE_MID) if is_back else (lib.BONE_DARK, lib.BONE_HIGH, lib.BONE_SPEC)
    lib.draw_shaded_capsule(canvas, wrist, palm, 1.4, 1.2, cd, cm, ch, outline=True)

    d = ImageDraw.Draw(canvas)
    claw_col = lib.BONE_SPEC if not is_back else lib.BONE_HIGH
    for f_off in (-3.4 * spread, 0.0, 3.4 * spread):
        tip = (palm[0] + ux * 5.6 + nx * f_off, palm[1] + uy * 5.6 + ny * f_off)
        d.line([palm, tip], fill=lib.OUTLINE, width=2)
        d.line([palm, tip], fill=claw_col, width=1)


def draw_iron_cage_body(
    canvas: Image.Image,
    center: tuple[float, float],
    tilt_deg: float,
    pulse: float,
    swell: float = 1.0,
    hand_phase: float = 0.0,
):
    """
    核心刑具躯体：黑铁铆钉尖刺囚笼 + 笼内剧烈搏动的白金/猩红痛苦火心 + 3 只探缝乱抓枯手！
    """
    def rp(dx: float, dy: float):
        return rot_pt(center, dx * swell, dy * swell, tilt_deg)

    # 1. 笼子后侧暗铁栅栏
    d = ImageDraw.Draw(canvas)
    for bx in (-9.0, -3.0, 3.0, 9.0):
        d.line([rp(bx, -12.0), rp(bx, 11.0)], fill=lib.IRON_VOID, width=2)

    # 2. 笼内剧烈搏动的「痛苦火心」+ 跃动炽焰舌！
    heart_r = (6.8 + pulse * 3.4) * swell
    # 外层血焰光晕
    hx, hy = center
    arr = np.array(canvas)
    yy, xx = np.mgrid[0:H, 0:W]
    dist = np.hypot((xx - hx) * 0.92, (yy - (hy + 1.0)) * 0.85)
    # 火焰向上摇曳扰动
    flame_wave = np.sin(xx * 0.45 + hand_phase * 2.0) * 1.6 * np.clip((hy - yy) / 14.0, 0.0, 1.0)
    eff = dist - flame_wave

    arr[eff <= heart_r + 2.8] = lib.EMBER_DEEP
    arr[eff <= heart_r + 1.4] = lib.EMBER_RED
    arr[eff <= heart_r * 0.86] = lib.EMBER_ORANGE
    arr[eff <= heart_r * 0.62] = lib.EMBER_GOLD
    if pulse > 0.35:
        arr[eff <= heart_r * (0.34 + 0.25 * pulse)] = lib.EMBER_WHITE
    canvas.paste(Image.fromarray(arr, "RGBA"))

    # 笼内火心飞窜火星
    d = ImageDraw.Draw(canvas)
    for k in range(5):
        a = hand_phase * 1.5 + k * 1.25
        sx, sy = rp(math.cos(a) * 6.5, -6.0 - (k % 3) * 3.5 + math.sin(a) * 2.0)
        ix, iy = int(round(sx)), int(round(sy))
        if 1 <= ix < W - 1 and 1 <= iy < H - 1:
            d.point((ix, iy), fill=lib.EMBER_WHITE if k == 0 else lib.EMBER_GOLD)

    # 3. 3 只从铁栅栏缝里疯抓探出的苍白枯手！
    w1 = math.sin(hand_phase) * 18.0
    w2 = math.cos(hand_phase * 1.3 + 1.0) * 22.0
    w3 = math.sin(hand_phase * 0.9 + 2.2) * 16.0
    draw_reaching_hand(canvas, rp(10.0, -3.5), -14.0 + w1 + tilt_deg, spread=1.05, is_back=False)
    draw_reaching_hand(canvas, rp(9.5, 4.5), 16.0 + w2 + tilt_deg, spread=0.95, is_back=False)
    draw_reaching_hand(canvas, rp(-1.5, -12.5), -88.0 + w3 + tilt_deg, spread=1.1, is_back=True)

    # 4. 前层厚重铁处女前栅栏 + 顶底铆钉宽铁箍 + 顶部三根尖刺！
    for bx in (-11.5, -5.8, 0.0, 5.8, 11.5):
        lib.draw_shaded_capsule(canvas, rp(bx, -12.5), rp(bx, 11.5), 1.05, 1.05, lib.IRON_VOID, lib.IRON_DARK, lib.IRON_HIGH, outline=True)

    # 顶部厚重尖刺铁盖环
    top_band = [rp(-13.8, -14.5), rp(13.8, -14.5), rp(12.6, -10.2), rp(-12.6, -10.2)]
    lib.draw_shaded_poly(canvas, top_band, lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID, lib.IRON_SPEC, outline=True)

    # 顶冠 3 根尖刺 + 吊环残钩
    for sp_x, sp_h in ((-8.0, 6.0), (0.0, 8.8), (8.0, 6.0)):
        tri = [rp(sp_x - 2.3, -14.2), rp(sp_x, -14.2 - sp_h), rp(sp_x + 2.3, -14.2)]
        lib.draw_shaded_poly(canvas, tri, lib.IRON_VOID, lib.IRON_MID, lib.IRON_HIGH, lib.IRON_SPEC, outline=True)

    # 底部厚重铁底盘
    bot_band = [rp(-13.5, 9.2), rp(13.5, 9.2), rp(11.5, 13.8), rp(-11.5, 13.8)]
    lib.draw_shaded_poly(canvas, bot_band, lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID, lib.IRON_HIGH, outline=True)


def draw_ground_flame_blast(w: int, h: int, cx: float, cy: float, rx: float, ry: float, intensity: float = 1.0) -> Image.Image:
    """铁笼扑砸落地瞬间向左右翻卷的炽焰热浪 Smear！"""
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.sqrt(((xx - cx) / max(1.0, rx)) ** 2 + ((yy - cy) / max(1.0, ry)) ** 2)

    if intensity >= 0.85:
        arr[(d >= 0.45) & (d <= 1.08)] = lib.EMBER_DEEP
        arr[(d >= 0.56) & (d <= 0.98)] = lib.EMBER_RED
        arr[(d >= 0.68) & (d <= 0.90)] = lib.EMBER_ORANGE
        arr[(d >= 0.74) & (d <= 0.84)] = lib.EMBER_WHITE
    else:
        arr[(d >= 0.72) & (d <= 1.04)] = lib.EMBER_DEEP
        arr[(d >= 0.79) & (d <= 0.96)] = lib.EMBER_RED

    # 左右对称喷射热浪火舌
    rng = np.random.default_rng(int(rx * 13))
    for k in range(14 if intensity >= 0.85 else 7):
        side = -1 if k % 2 == 0 else 1
        sx = int(round(cx + side * rng.uniform(rx * 0.4, rx * 1.1)))
        sy = int(round(cy - rng.uniform(1.0, 14.0)))
        if 1 <= sx < w - 1 and 1 <= sy < h - 1:
            arr[sy, sx] = lib.EMBER_WHITE if k < 4 else (lib.EMBER_GOLD if k % 2 == 0 else lib.EMBER_RED)
    return Image.fromarray(arr, "RGBA")


def render_cage_pose(
    *,
    cx_off: float = 0.0,
    lift_y: float = 0.0,
    crouch: float = 0.0,
    tilt_deg: float = 6.0,
    pulse: float = 0.4,
    swell: float = 1.0,
    leg_phase: float = 0.0,
    leg_stride: float = 0.0,
    hand_phase: float = 0.0,
    tuck_legs: bool = False,
    blast_cfg: tuple[float, float, float, float, float] | None = None,
) -> Image.Image:
    cx = CENTER_X + cx_off
    body_y = 48.0 + crouch - lift_y
    body_c = (cx, body_y)

    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    if blast_cfg is not None:
        canvas = Image.alpha_composite(canvas, draw_ground_flame_blast(W, H, *blast_cfg))

    # 计算 4 条蛛节铁骨足（后外、后内、前内、前外；步态呈真实蜘蛛反相交替！）
    def calc_leg(side_x: float, span_x: float, ph_off: float, knee_lift_h: float):
        sock = rot_pt(body_c, side_x, 9.0, tilt_deg)
        if tuck_legs:
            tip = (cx + span_x * 0.78, body_y + 18.0)
            knee = (cx + span_x * 1.08, body_y + 2.0)
            return sock, knee, tip
        s = math.sin(leg_phase + ph_off)
        c = math.cos(leg_phase + ph_off)
        step_x = s * leg_stride
        step_lift = max(0.0, c) * (leg_stride * 0.65)
        tip = (cx + span_x + step_x, GROUND_Y - step_lift)
        knee_x = (sock[0] + tip[0]) * 0.5 + (9.5 if span_x > 0 else -9.5)
        knee_y = min(sock[1], tip[1]) - knee_lift_h - step_lift * 0.45
        return sock, (knee_x, knee_y), tip

    # 1. 后景两足（宽幅高拱诡谲铁蛛长足！）
    s_bl, k_bl, t_bl = calc_leg(-9.0, -26.0, 0.0, 14.5)
    s_br, k_br, t_br = calc_leg(9.0, 27.0, math.pi, 15.0)
    draw_spider_leg(canvas, s_bl, k_bl, t_bl, is_back=True)
    draw_spider_leg(canvas, s_br, k_br, t_br, is_back=True)

    # 2. 中央尖刺铁囚笼 + 痛苦火心 + 3 只探缝枯手
    draw_iron_cage_body(canvas, body_c, tilt_deg, pulse, swell=swell, hand_phase=hand_phase)

    # 3. 前景两足（大跨度尖刺蛛足！）
    s_fl, k_fl, t_fl = calc_leg(-6.5, -19.0, math.pi, 12.5)
    s_fr, k_fr, t_fr = calc_leg(6.5, 20.5, 0.0, 13.0)
    draw_spider_leg(canvas, s_fl, k_fl, t_fl, is_back=False)
    draw_spider_leg(canvas, s_fr, k_fr, t_fr, is_back=False)

    return lib.add_solid_outline(canvas, lib.OUTLINE, skip_bright_glow=True)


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
        pulse = 0.35 + 0.50 * (0.5 + 0.5 * math.sin(ph * 2.0))
        frames.append(render_cage_pose(
            crouch=s * 1.4,
            tilt_deg=5.0 + s * 3.0,
            pulse=pulse,
            leg_phase=0.0,
            leg_stride=0.0,
            hand_phase=ph,
        ))
    return frames


def build_walk8() -> list[Image.Image]:
    """四条铁骨蛛足大开大合高速交错狂奔！"""
    frames = []
    for i in range(8):
        ph = (i / 8.0) * math.tau
        bob = abs(math.sin(ph)) * 2.8
        frames.append(render_cage_pose(
            crouch=1.5 - bob,
            tilt_deg=11.0 + math.sin(ph) * 5.0,
            pulse=0.65 + 0.25 * math.sin(ph * 2.0),
            leg_phase=ph,
            leg_stride=9.5,
            hand_phase=ph * 1.5,
        ))
    return frames


def build_attack12() -> list[Image.Image]:
    """
    12 帧铁笼腾跃重砸热浪扑击：
      - F0..F4 : 四足猛压贴地蓄力、火心骤然白热膨胀！
      - F5..F7 : 猛然高跃腾空（离地 14px，四足利爪收拢下扑！）
      - F8     : ★★★ 轰然砸地！炸开贴地左右翻腾炽焰热浪 Smear！
      - F9..F11: 余浪扩散 + 铁笼弹稳回正
    """
    specs = [
        # (cx_off, lift, crouch, tilt, pulse, swell, tuck, blast)
        (-1.0, 0.0, 2.5, 4.0, 0.55, 1.00, False, None),
        (-2.2, 0.0, 5.2, -4.0, 0.72, 1.03, False, None),
        (-3.0, 0.0, 7.4, -8.0, 0.88, 1.07, False, None),
        (-3.2, 0.0, 8.2, -10.0, 0.96, 1.10, False, None),
        (-2.0, 0.0, 7.6, -6.0, 1.00, 1.12, False, None),
        (1.0, 9.5, 0.0, 14.0, 1.00, 1.06, True, None),
        (4.5, 14.5, 0.0, 22.0, 1.00, 1.04, True, None),
        (6.8, 8.0, 0.0, 26.0, 1.00, 1.06, True, None),
        # F8 ★★★ 铁笼重砸落地爆发帧！
        (8.0, 0.0, 8.5, 14.0, 1.00, 1.12, False, (CENTER_X + 8.0, GROUND_Y, 34.0, 10.5, 1.0)),
        # F9 余浪扩散
        (7.2, 0.0, 5.5, 10.0, 0.72, 1.04, False, (CENTER_X + 8.0, GROUND_Y, 38.0, 11.5, 0.55)),
        # F10..F11 回稳
        (4.0, 0.0, 2.5, 7.0, 0.48, 1.00, False, None),
        (1.2, 0.0, 0.8, 5.5, 0.38, 1.00, False, None),
    ]
    frames = []
    for idx, (cxo, lift, cr, tl, pu, sw, tk, bl) in enumerate(specs):
        frames.append(render_cage_pose(
            cx_off=cxo, lift_y=lift, crouch=cr, tilt_deg=tl,
            pulse=pu, swell=sw, hand_phase=idx * 0.7, tuck_legs=tk, blast_cfg=bl,
        ))
    return frames


def build_hurt5() -> list[Image.Image]:
    poses = [
        render_cage_pose(cx_off=-2.0, crouch=2.0, tilt_deg=-10.0, pulse=0.85, hand_phase=0.5),
        render_cage_pose(cx_off=-4.0, crouch=3.5, tilt_deg=-18.0, pulse=1.00, swell=1.06, hand_phase=1.2),
        render_cage_pose(cx_off=-3.0, crouch=2.5, tilt_deg=-12.0, pulse=0.90, hand_phase=1.8),
        render_cage_pose(cx_off=-1.2, crouch=1.0, tilt_deg=-2.0, pulse=0.55, hand_phase=2.4),
        render_cage_pose(cx_off=-0.2, crouch=0.2, tilt_deg=4.0, pulse=0.40, hand_phase=3.0),
    ]
    poses[1] = lib.apply_hurt_flash(poses[1], "white")
    poses[2] = lib.apply_hurt_flash(poses[2], "crimson")
    return poses


def draw_explosion_frame(step_after_blast: int, seed: int = 55) -> Image.Image:
    """
    绘制 F5..F13 共 9 帧史诗级「铁笼撑爆 + 血月炽金殉爆冲击波 + 旋转飞散断铁栅」！
    step_after_blast = 0 对应 F5（精准触发 AOE 连锁爆炸帧！）
    """
    arr = np.zeros((H, W, 4), dtype=np.uint8)
    cx, cy = CENTER_X, 50.0
    yy, xx = np.mgrid[0:H, 0:W]
    dx = xx - cx
    dy = yy - cy
    dist = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)
    rng = np.random.default_rng(seed + step_after_blast * 17)

    if step_after_blast == 0:
        # F5: ★★★ 巨型锐利不规则尖刺星芒爆裂冲击闪 + 白金灼热核（零接缝！）
        spike = np.maximum(0.0, np.cos(ang * 7.0 + 0.3)) ** 2.2 * 15.0 + np.maximum(0.0, np.sin(ang * 11.0 + 1.1)) ** 3.0 * 9.0
        star = 24.0 + spike
        arr[dist <= star] = lib.EMBER_RED
        arr[dist <= star * 0.78] = lib.EMBER_ORANGE
        arr[dist <= star * 0.56] = lib.EMBER_GOLD
        arr[dist <= star * 0.36] = lib.EMBER_WHITE
    elif step_after_blast <= 5:
        # F6..F10: 翻腾的多团血焰炽金像素爆炸云 + 扩张猩红冲击环！
        t = step_after_blast / 5.0
        ring_r = 22.0 + t * 20.0
        ring_w = max(1.8, 5.2 - t * 3.2)
        ring_d = np.abs(dist - ring_r)
        arr[ring_d <= ring_w] = lib.EMBER_DEEP if t > 0.5 else lib.EMBER_RED
        arr[ring_d <= ring_w * 0.5] = lib.EMBER_ORANGE if t < 0.65 else lib.EMBER_RED

        # 7 团层次丰富的翻腾爆炸火球云
        puffs = [
            (0.0, 0.0, 19.0 * (1.0 - t * 0.32)),
            (-11.0 - t * 6.0, -7.0 - t * 5.0, 12.5 * (1.0 - t * 0.35)),
            (12.0 + t * 6.0, -6.0 - t * 6.0, 13.0 * (1.0 - t * 0.35)),
            (-13.0 - t * 5.0, 7.0 + t * 2.0, 11.5 * (1.0 - t * 0.42)),
            (13.0 + t * 5.0, 6.0 + t * 2.0, 11.5 * (1.0 - t * 0.42)),
            (0.0, -14.0 - t * 7.0, 11.0 * (1.0 - t * 0.35)),
            (3.0, 10.0, 9.5 * (1.0 - t * 0.48)),
        ]
        cloud = np.zeros((H, W), dtype=np.float32)
        for px_o, py_o, pr in puffs:
            if pr <= 1.2:
                continue
            pd = np.hypot(xx - (cx + px_o), yy - (cy + py_o))
            cloud = np.maximum(cloud, np.clip(1.0 - pd / pr, 0.0, 1.0))

        # 随时间由白金/炽橙逐渐冷却成猩红/暗灰烟团并开始中空破碎（修复 numpy bool 数组掩码！）
        hole = (rng.random((H, W)) < (t * 0.38)) if step_after_blast >= 3 else np.zeros((H, W), dtype=bool)
        keep = ~hole
        arr[(cloud > 0.10) & keep] = lib.ASH_DARK if t > 0.74 else lib.EMBER_DEEP
        arr[(cloud > 0.28) & keep] = lib.EMBER_DEEP if t > 0.74 else lib.EMBER_RED
        arr[(cloud > 0.48) & keep] = lib.EMBER_RED if t > 0.58 else lib.EMBER_ORANGE
        arr[(cloud > 0.68) & keep] = lib.EMBER_ORANGE if t > 0.45 else lib.EMBER_GOLD
        if step_after_blast <= 2:
            arr[(cloud > 0.82) & keep] = lib.EMBER_WHITE
    else:
        # F11..F13: 残余散碎血红余烬与黑灰颗粒消散
        t = (step_after_blast - 5) / 3.0
        n_dots = int(42 * (1.0 - t * 0.72))
        for k in range(n_dots):
            a = float(rng.uniform(0, math.tau))
            rad = float(rng.uniform(6.0, 34.0)) * (0.75 + t * 0.4)
            sx = int(round(cx + math.cos(a) * rad))
            sy = int(round(cy + math.sin(a) * rad - t * 8.0))
            if 1 <= sx < W - 1 and 1 <= sy < H - 1:
                arr[sy, sx] = lib.EMBER_RED if k % 3 == 0 else (lib.EMBER_DEEP if k % 3 == 1 else lib.ASH_MID)

    im = Image.fromarray(arr, "RGBA")

    # 前 6 帧叠加 6 根向外高速旋转崩飞的黑铁断栅栏碎片！
    if step_after_blast <= 5:
        d = ImageDraw.Draw(im)
        t = step_after_blast / 5.0
        for k in range(6):
            fa = (k / 6.0) * math.tau + 0.35
            r_fly = 12.0 + t * 28.0
            fx = cx + math.cos(fa) * r_fly
            fy = cy + math.sin(fa) * r_fly + (t * t * 14.0)
            bar_a = fa + step_after_blast * 0.85
            p0 = (fx - math.cos(bar_a) * 3.8, fy - math.sin(bar_a) * 3.8)
            p1 = (fx + math.cos(bar_a) * 3.8, fy + math.sin(bar_a) * 3.8)
            d.line([p0, p1], fill=lib.OUTLINE, width=3)
            d.line([p0, p1], fill=lib.IRON_HIGH if k % 2 == 0 else lib.EMBER_ORANGE, width=1)

    return im


def build_death14() -> list[Image.Image]:
    """
    14 帧超大连锁殉爆死亡动画（精准在 F5 撑爆，匹配 EnemyController 的 F5 AOE 连锁判定！）：
      - F0..F3 : 铁笼剧烈膨胀撑裂红白闪烁
      - F4     : 瞬息坍缩成纯黑曜灼金核（反差蓄压 1 帧，引爆极强冲击力！）
      - F5     : ★★★ 铁笼彻底撑爆！巨型星芒血月冲击波 + 6 块黑铁断栅栏崩飞！
      - F6..F13: 血焰炽金翻腾蘑菇云与火星残烬扩散消散！
    """
    f0 = render_cage_pose(crouch=2.0, tilt_deg=-8.0, pulse=0.95, swell=1.08, hand_phase=0.5)
    f1 = lib.apply_hurt_flash(render_cage_pose(crouch=3.0, tilt_deg=6.0, pulse=1.0, swell=1.18, hand_phase=1.2), "white")
    f2 = lib.apply_hurt_flash(render_cage_pose(crouch=1.5, tilt_deg=-10.0, pulse=1.0, swell=1.26, hand_phase=2.0), "crimson")
    f3 = lib.apply_hurt_flash(render_cage_pose(crouch=0.0, tilt_deg=4.0, pulse=1.0, swell=1.34, hand_phase=2.8), "white")

    # F4: 瞬息高压黑曜坍缩球（外圈炽金高压环）
    f4 = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d4 = ImageDraw.Draw(f4)
    cx, cy = int(CENTER_X), 50
    d4.ellipse([(cx - 12, cy - 12), (cx + 12, cy + 12)], fill=lib.EMBER_GOLD)
    d4.ellipse([(cx - 10, cy - 10), (cx + 10, cy + 10)], fill=lib.OUTLINE)

    frames = [f0, f1, f2, f3, f4]
    for s in range(9):
        frames.append(draw_explosion_frame(s, seed=55))
    return frames


def build_preview(idle, walk, attack, hurt, death):
    road = Image.open(ROOT / "Assets" / "Sprites" / "Environment" / "Cemetery" / "road_25d_tile.png").convert("RGBA")
    ash_f0 = Image.open(ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle8.png").convert("RGBA").crop((0, 0, 96, 96))
    cw, ch = 512, 300
    canvas = Image.new("RGBA", (cw, ch), (18, 15, 24, 255))
    canvas.paste(road.crop((0, 0, cw, 232)), (0, 0))
    canvas.paste(road.crop((0, 120, cw, 188)), (0, 232))
    draw = ImageDraw.Draw(canvas)
    rows_y = [88, 190, 286]
    for ry in rows_y:
        draw.line([(0, ry), (cw, ry)], fill=(255, 220, 120, 75))

    def paste_s(im, scale, foot_y, x_center, floor_y):
        nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
        s = im.resize((nw, nh), Image.NEAREST)
        canvas.paste(s, (x_center - nw // 2, floor_y - round(foot_y * scale)), s)

    # Row 1: Ash标尺 + Idle + Walk F1 + Walk F5 + Hurt白闪
    paste_s(ash_f0, 0.62, 90, 44, rows_y[0])
    paste_s(idle[0], 0.92, 72, 134, rows_y[0])
    paste_s(walk[1], 0.92, 72, 234, rows_y[0])
    paste_s(walk[5], 0.92, 72, 334, rows_y[0])
    paste_s(hurt[1], 0.92, 72, 442, rows_y[0])

    # Row 2: Attack F3(压低蓄力) | F6(高跃扑空!) | F8(铁笼砸地热浪!) | F9(余浪) | F11(回正)
    for k, fi in enumerate((3, 6, 8, 9, 11)):
        paste_s(attack[fi], 0.92, 72, 56 + k * 100, rows_y[1])

    # Row 3: Death F2(膨胀红闪) | F4(黑曜坍缩蓄压) | F5(星芒大殉爆!) | F7(血焰蘑菇云) | F10(余烬)
    for k, fi in enumerate((2, 4, 5, 7, 10)):
        paste_s(death[fi], 0.92, 72, 56 + k * 100, rows_y[2])

    out_prev = PREVIEW_DIR / "cinder_cage_qa_3x.png"
    canvas.resize((cw * 3, ch * 3), Image.NEAREST).save(out_prev)
    print("OK! QA preview saved:", out_prev)


def main():
    idle = build_idle8()
    walk = build_walk8()
    attack = build_attack12()
    hurt = build_hurt5()
    death = build_death14()

    pack_strip(idle, OUT_DIR / "cinder_cage_idle8.png")
    pack_strip(walk, OUT_DIR / "cinder_cage_walk8.png")
    pack_strip(attack, OUT_DIR / "cinder_cage_attack12.png")
    pack_strip(hurt, OUT_DIR / "cinder_cage_hurt5.png")
    pack_strip(death, OUT_DIR / "cinder_cage_death14.png")
    build_preview(idle, walk, attack, hurt, death)
    print("OK! Built 5 Cinder Cage sheets.")


if __name__ == "__main__":
    main()
