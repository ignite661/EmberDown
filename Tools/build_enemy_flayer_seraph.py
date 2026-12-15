"""
EmberDown 奇异地狱怪 ③：千眼裂骸鞭魔 (flayer_seraph)
严格对齐 COOP_BOARD.md Round 2 资产契约：
  - 单帧尺寸：208x96（对称超宽画布，FlipH 零偏移！角色居中 x=104，脚底参考线 y=80，默认朝右）
  - 实机缩放：0.86x（浮空修长 ~50px 堕落炽天使异形！）
  - 视觉核心：倒悬浮空蜿蜒骨刺脊柱尾骨 + 外翻怒放成 6 根黑铁苍骨花瓣肋翼的裂开胸腔
             + 胸腔正中渗血睁开的巨型炽金竖瞳 + 头顶断碎黑铁荆棘光环与无面垂颅
             + 双臂异化为两条带倒刺火星的熔铁骨节长鞭！
  - 5 套大开大合精灵表：
      1. flayer_seraph_idle8.png    (8f, 110ms, 肋骨花瓣呼吸张合 + 竖瞳凝视 + 双鞭毒蛇柔摆)
      2. flayer_seraph_walk8.png    (8f, 95ms, 优雅后仰飘掠 + 血绸与双鞭曳火)
      3. flayer_seraph_attack14.png (14f, 56ms, F0~F6 双鞭极限后张+血瞳十字亮光 -> F7 跨屏 95px 双绞骨鞭 Smear!)
      4. flayer_seraph_hurt5.png    (5f, 52ms)
      5. flayer_seraph_death12.png  (12f, 60ms, 胸口血瞳十字爆裂 + 肋翼散崩化灰!)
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

W, H = 208, 96
CENTER_X = 104.0
GROUND_Y = 80.0


def rot_pt(origin: tuple[float, float], dx: float, dy: float, deg: float) -> tuple[float, float]:
    r = math.radians(deg)
    ca, sa = math.cos(r), math.sin(r)
    return (origin[0] + dx * ca - dy * sa, origin[1] + dx * sa + dy * ca)


def draw_spine_tail(canvas: Image.Image, waist: tuple[float, float], phase: float, sway_x: float = 0.0):
    """蜿蜒悬垂的苍白骨节脊柱长尾 + 尖锐尾骨铁刺 + 两条暗血红碎绸带！"""
    ctrl = [
        waist,
        (waist[0] - 4.5 + sway_x * 0.35, waist[1] + 9.0),
        (waist[0] + 3.5 + sway_x * 0.70 + math.sin(phase) * 3.5, waist[1] + 19.0),
        (waist[0] - 5.0 + sway_x + math.sin(phase - 1.3) * 4.5, waist[1] + 29.0),
    ]
    pts = lib.sample_bezier(ctrl, 12)

    # 脊柱背后飘荡的暗血红破绸带
    lib.draw_tattered_cloak(
        canvas,
        shoulder=(waist[0] - 3.0, waist[1] - 2.0),
        back_reach=18.0,
        drop=25.0,
        phase=phase,
        wave_amp=3.2,
        swing_x=sway_x * 0.8,
    )

    # 逐节绘制骨刺椎骨（越往下越细，尾端成锋利骨矛！）
    for i in range(len(pts) - 1):
        u = i / float(len(pts) - 1)
        r0 = max(1.0, 3.0 * (1.0 - u * 0.72))
        r1 = max(0.8, 2.7 * (1.0 - (u + 0.08) * 0.72))
        cd = lib.BONE_DARK if i % 2 == 0 else lib.IRON_DARK
        cm = lib.BONE_MID if i % 2 == 0 else lib.IRON_MID
        ch = lib.BONE_HIGH if i % 2 == 0 else lib.IRON_HIGH
        lib.draw_shaded_capsule(canvas, pts[i], pts[i + 1], r0, r1, cd, cm, ch, outline=True)

        # 背侧每隔一节伸出一根锋利骨棘刺
        if i % 2 == 1 and i < len(pts) - 2:
            px, py = pts[i]
            sp = [(px, py - 1.5), (px - 5.2 * (1.0 - u * 0.5), py - 0.5), (px, py + 1.5)]
            lib.draw_shaded_poly(canvas, sp, lib.BONE_DARK, lib.BONE_MID, lib.BONE_SPEC, outline=True)


def draw_rib_wings(canvas: Image.Image, chest: tuple[float, float], tilt_deg: float, spread: float, is_back: bool = False):
    """
    标志性怪诞翼骨：胸腔肋骨向外怒放翻开成 3 对（共 6 根）弯曲黑铁苍骨花瓣肋翼！
    """
    side = -1.0 if is_back else 1.0
    for k, (dy_off, length, base_ang) in enumerate(((-6.0, 21.0, -48.0), (0.0, 25.0, -14.0), (6.0, 19.0, 22.0))):
        ang = base_ang - spread * 22.0 * (1.0 if k < 2 else -0.5)
        root = rot_pt(chest, side * 3.5, dy_off, tilt_deg)
        rad = math.radians(ang if side > 0 else (180.0 - ang)) + math.radians(tilt_deg)
        mid = (root[0] + math.cos(rad) * (length * 0.56), root[1] + math.sin(rad) * (length * 0.56) - 3.5)
        tip = (root[0] + math.cos(rad) * length, root[1] + math.sin(rad) * length + (3.2 if k > 0 else -4.0))

        # 弯曲苍骨肋翼 + 猩红膜脉
        pts = lib.sample_bezier([root, mid, tip], 8)
        for j in range(len(pts) - 1):
            u = j / float(len(pts) - 1)
            r0 = max(0.8, 2.5 * (1.0 - u * 0.72))
            r1 = max(0.7, 2.2 * (1.0 - (u + 0.12) * 0.72))
            if is_back:
                lib.draw_shaded_capsule(canvas, pts[j], pts[j + 1], r0, r1, lib.IRON_VOID, lib.BONE_DARK, lib.BONE_MID, outline=True)
            else:
                lib.draw_shaded_capsule(canvas, pts[j], pts[j + 1], r0, r1, lib.BONE_DARK, lib.BONE_MID, lib.BONE_SPEC, outline=True)

        # 肋骨根部暗血红筋膜点睛
        d = ImageDraw.Draw(canvas)
        d.line([root, mid], fill=lib.EMBER_DEEP if is_back else lib.EMBER_RED, width=1)


def draw_chest_eye_and_halo(canvas: Image.Image, chest: tuple[float, float], tilt_deg: float, eye_charge: float, halo_float: float):
    """
    核心诡谲焦点：
    1. 裂开黑铁胸廓中央一颗巨大睁开的【猩红/炽金/白金竖瞳血眼】；
    2. 上方细长无面垂颅 + 断碎倾斜的【黑铁荆棘圣环】！
    """
    def rp(dx: float, dy: float):
        return rot_pt(chest, dx, dy, tilt_deg)

    # 暗黑胸廓框架
    core_poly = [rp(-7.5, -10.5), rp(7.5, -10.5), rp(9.5, 0.0), rp(5.5, 11.0), rp(-5.5, 11.0), rp(-9.5, 0.0)]
    lib.draw_shaded_poly(canvas, core_poly, lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID, lib.IRON_HIGH, outline=True)

    # 胸口巨型杏仁血瞳！（随 eye_charge 从猩红渐睁至白金暴亮！）
    eye_h = 5.2 + eye_charge * 3.8
    eye_w = 5.5 + eye_charge * 1.4
    eye_pts = [
        rp(-eye_w, 0.0), rp(-eye_w * 0.45, -eye_h), rp(eye_w * 0.45, -eye_h),
        rp(eye_w, 0.0), rp(eye_w * 0.45, eye_h), rp(-eye_w * 0.45, eye_h),
    ]
    d = ImageDraw.Draw(canvas)
    d.polygon([(round(x), round(y)) for x, y in eye_pts], fill=lib.EMBER_DEEP, outline=lib.OUTLINE)

    # 虹膜层
    ir_pts = [
        rp(-eye_w * 0.72, 0.0), rp(0.0, -eye_h * 0.78), rp(eye_w * 0.72, 0.0), rp(0.0, eye_h * 0.78)
    ]
    ir_col = lib.EMBER_WHITE if eye_charge > 0.85 else (lib.EMBER_GOLD if eye_charge > 0.50 else lib.EMBER_RED)
    d.polygon([(round(x), round(y)) for x, y in ir_pts], fill=ir_col)

    # 漆黑竖直蛇瞳（蓄力暴睁时瞳仁周围迸射炽金十字星芒！）
    d.line([rp(0.8, -eye_h * 0.65), rp(0.8, eye_h * 0.65)], fill=lib.OUTLINE, width=2)
    if eye_charge > 0.65:
        ec = rp(0.8, 0.0)
        ray = 7.0 + eye_charge * 8.0
        d.line([(ec[0] - ray, ec[1]), (ec[0] + ray, ec[1])], fill=lib.EMBER_WHITE if eye_charge > 0.85 else lib.EMBER_GOLD, width=1)
        d.line([(ec[0], ec[1] - ray * 0.9), (ec[0], ec[1] + ray * 0.9)], fill=lib.EMBER_WHITE if eye_charge > 0.85 else lib.EMBER_GOLD, width=1)

    # 上方无面苍白垂颅（无眼无口、只剩尖锐冷冽骨面罩，圣洁又恐怖！）
    head_c = rp(1.5, -17.0)
    skull = [
        (head_c[0] - 4.0, head_c[1] - 6.0),
        (head_c[0] + 1.5, head_c[1] - 7.5),
        (head_c[0] + 5.2, head_c[1] - 1.5),
        (head_c[0] + 3.2, head_c[1] + 5.5),
        (head_c[0] - 2.5, head_c[1] + 4.5),
        (head_c[0] - 4.8, head_c[1] - 1.0),
    ]
    lib.draw_shaded_poly(canvas, skull, lib.BONE_DARK, lib.BONE_MID, lib.BONE_HIGH, lib.BONE_SPEC, outline=True)
    # 脸中央一道血泪竖缝
    d = ImageDraw.Draw(canvas)
    d.line([(head_c[0] + 2.5, head_c[1] - 4.0), (head_c[0] + 2.0, head_c[1] + 3.5)], fill=lib.EMBER_RED, width=1)

    # 头顶悬浮的断碎荆棘黑铁圣环（光环）！
    hc = (head_c[0] - 1.0, head_c[1] - 10.5 + halo_float)
    for deg_s in range(-150, 140, 18):
        if -15 <= deg_s <= 28:
            continue  # 刻意残缺的圣环断口！
        a0 = math.radians(deg_s)
        a1 = math.radians(deg_s + 16)
        p0 = (hc[0] + math.cos(a0) * 10.5, hc[1] + math.sin(a0) * 3.2)
        p1 = (hc[0] + math.cos(a1) * 10.5, hc[1] + math.sin(a1) * 3.2)
        d.line([p0, p1], fill=lib.OUTLINE, width=3)
        d.line([p0, p1], fill=lib.EMBER_GOLD if eye_charge > 0.7 else lib.IRON_SPEC, width=1)


def draw_bone_whip(canvas: Image.Image, ctrl_pts: list[tuple[float, float]], charge: float = 0.2, is_back: bool = False):
    """绘制熔铁倒刺骨节长鞭（平时如毒蛇柔摆，蓄力时鞭节逐段通红灼亮！）。"""
    pts = lib.sample_bezier(ctrl_pts, 18)
    d = ImageDraw.Draw(canvas)
    for i in range(len(pts) - 1):
        u = i / float(len(pts) - 1)
        w_out = 4 if u < 0.35 else 3
        d.line([pts[i], pts[i + 1]], fill=lib.OUTLINE, width=w_out)
        if charge > 0.65:
            col = lib.EMBER_WHITE if u > 0.72 else (lib.EMBER_GOLD if u > 0.35 else lib.EMBER_RED)
        elif charge > 0.30:
            col = lib.EMBER_ORANGE if u > 0.60 else (lib.EMBER_RED if i % 2 == 0 else lib.IRON_MID)
        else:
            col = (lib.IRON_DARK if is_back else lib.IRON_HIGH) if i % 2 == 0 else (lib.EMBER_DEEP if u > 0.5 else lib.BONE_MID)
        d.line([pts[i], pts[i + 1]], fill=col, width=max(1, w_out - 2))

        # 鞭身倒刺
        if i % 3 == 2 and i < len(pts) - 1:
            vx = pts[i + 1][0] - pts[i][0]
            vy = pts[i + 1][1] - pts[i][1]
            vl = max(1e-4, math.hypot(vx, vy))
            nx, ny = -vy / vl, vx / vl
            side = 1.0 if (i % 6 == 2) else -1.0
            sp_tip = (pts[i][0] + nx * side * 3.2, pts[i][1] + ny * side * 3.2)
            d.line([pts[i], sp_tip], fill=lib.EMBER_RED if charge > 0.4 else lib.BONE_HIGH, width=1)


def draw_cross_screen_whip_smear(w: int, h: int, origin: tuple[float, float], reach_x: float, intensity: float = 1.0, seed: int = 99) -> Image.Image:
    """
    核心震撼杀招：跨屏 95px 双绞血月炽金骨鞭 Smear 裂空抽击（带鞭梢白金音爆星环 + 飞溅血焰火星）！
    确保整个长度完全落在 208px 对称宽画布内（x=104 -> x=199 < 208，零裁边！）。
    """
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    ox, oy = origin
    rng = np.random.default_rng(seed)

    # 两条上下剧烈交错抽击的 S 型鞭浪轨迹
    for wave_idx, (amp, freq, ph, y_bias) in enumerate(((10.5, 2.2, 0.2, -3.5), (-8.5, 2.6, 1.4, 4.0))):
        pts = []
        steps = 80
        for s in range(steps + 1):
            u = s / float(steps)
            x = ox + u * reach_x
            # 前段微曲、中后段鞭浪猛震、鞭梢骤然甩直爆刺！
            env = math.sin(u * math.pi) * (1.0 - 0.35 * u)
            y = oy + y_bias * u + math.sin(u * math.tau * freq + ph) * amp * env
            pts.append((x, y, u))

        # 从外到内逐层硬像素栅格化（外血红 -> 炽橙 -> 炽金 -> 白金极亮鞭芯）
        bands = (
            [(5.4, lib.EMBER_DEEP), (3.8, lib.EMBER_RED), (2.4, lib.EMBER_ORANGE), (1.3, lib.EMBER_WHITE)]
            if intensity >= 0.85
            else [(3.0, lib.EMBER_DEEP), (1.8, lib.EMBER_RED), (0.9, lib.EMBER_ORANGE)]
        )
        for rad_b, col in bands:
            for x, y, u in pts:
                # 头部与中后段饱满、根部与极尖端收细
                r_local = max(0.6, rad_b * (0.45 + 0.75 * math.sin(u * math.pi)))
                if wave_idx == 1:
                    r_local *= 0.78
                ix0 = max(0, int(x - r_local))
                ix1 = min(w - 1, int(x + r_local))
                iy0 = max(0, int(y - r_local))
                iy1 = min(h - 1, int(y + r_local))
                for py in range(iy0, iy1 + 1):
                    for px in range(ix0, ix1 + 1):
                        if (px - x) ** 2 + (py - y) ** 2 <= r_local ** 2:
                            arr[py, px] = col

    # 鞭梢爆发白金/炽红音爆尖刺星芒！
    tip_x = min(w - 10.0, ox + reach_x)
    tip_y = oy
    yy, xx = np.mgrid[0:h, 0:w]
    td = np.hypot(xx - tip_x, yy - tip_y)
    ta = np.arctan2(yy - tip_y, xx - tip_x)
    if intensity >= 0.85:
        boom = 9.0 + np.maximum(0.0, np.cos(ta * 6.0)) ** 2.0 * 9.5
        arr[td <= boom] = lib.EMBER_RED
        arr[td <= boom * 0.70] = lib.EMBER_GOLD
        arr[td <= boom * 0.42] = lib.EMBER_WHITE
    else:
        ring = np.abs(td - 13.0)
        arr[ring <= 1.8] = lib.EMBER_RED

    # 整条鞭路上下迸溅 22 颗炽金/血红裂空火星
    for k in range(22 if intensity >= 0.85 else 10):
        u = float(rng.uniform(0.12, 1.02))
        sx = int(round(ox + u * reach_x + rng.uniform(-4, 4)))
        sy = int(round(oy + rng.uniform(-16, 16)))
        if 1 <= sx < w - 1 and 1 <= sy < h - 1:
            arr[sy, sx] = lib.EMBER_WHITE if (intensity >= 0.85 and k % 4 == 0) else (lib.EMBER_GOLD if k % 2 == 0 else lib.EMBER_RED)

    return Image.fromarray(arr, "RGBA")


def render_seraph_pose(
    *,
    cx_off: float = 0.0,
    float_y: float = 0.0,
    tilt_deg: float = -4.0,
    rib_spread: float = 0.25,
    eye_charge: float = 0.35,
    whip_charge: float = 0.25,
    phase: float = 0.0,
    sway_x: float = 0.0,
    whip1_ctrl: list[tuple[float, float]] | None = None,
    whip2_ctrl: list[tuple[float, float]] | None = None,
    whip_smear_cfg: tuple[float, float] | None = None,
) -> Image.Image:
    cx = CENTER_X + cx_off
    chest = (cx, 44.0 + float_y)
    waist = rot_pt(chest, -1.5, 11.5, tilt_deg)
    sh_b = rot_pt(chest, -6.5, -5.0, tilt_deg)
    sh_f = rot_pt(chest, 6.5, -4.5, tilt_deg)

    if whip1_ctrl is None:
        whip1_ctrl = [
            sh_b,
            (sh_b[0] - 18.0, sh_b[1] - 6.0 + math.sin(phase) * 5.0),
            (sh_b[0] - 32.0, sh_b[1] + 8.0 + math.cos(phase) * 7.0),
            (sh_b[0] - 24.0, sh_b[1] + 24.0 + math.sin(phase - 1.2) * 6.0),
        ]
    if whip2_ctrl is None:
        whip2_ctrl = [
            sh_f,
            (sh_f[0] + 16.0, sh_f[1] + 4.0 + math.cos(phase) * 5.0),
            (sh_f[0] + 26.0, sh_f[1] + 18.0 + math.sin(phase) * 6.0),
            (sh_f[0] + 15.0, sh_f[1] + 28.0 + math.cos(phase - 1.0) * 5.0),
        ]

    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # 1. 后景外翻肋骨翼 + 后景骨鞭
    draw_rib_wings(canvas, chest, tilt_deg, rib_spread, is_back=True)
    draw_bone_whip(canvas, whip1_ctrl, charge=whip_charge, is_back=True)

    # 2. 蜿蜒悬浮脊柱长尾 + 血红破绸带
    draw_spine_tail(canvas, waist, phase=phase, sway_x=sway_x)

    # 3. 胸廓血瞳 + 无面苍白垂颅 + 断碎黑铁荆棘圣环
    draw_chest_eye_and_halo(canvas, chest, tilt_deg, eye_charge=eye_charge, halo_float=math.sin(phase) * 1.4)

    # 4. 前景外翻肋骨翼 + 前景骨鞭
    draw_rib_wings(canvas, chest, tilt_deg, rib_spread, is_back=False)
    draw_bone_whip(canvas, whip2_ctrl, charge=whip_charge, is_back=False)

    canvas = lib.add_solid_outline(canvas, lib.OUTLINE, skip_bright_glow=True)

    # 5. 跨屏 95px 双绞裂空骨鞭 Smear！
    if whip_smear_cfg is not None:
        reach_x, inten = whip_smear_cfg
        sm = draw_cross_screen_whip_smear(W, H, (chest[0] + 6.0, chest[1] + 2.0), reach_x=reach_x, intensity=inten, seed=int(reach_x))
        canvas = Image.alpha_composite(canvas, sm)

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
        frames.append(render_seraph_pose(
            float_y=s * 2.2,
            tilt_deg=-4.0 + s * 3.5,
            rib_spread=0.22 + 0.16 * (0.5 + 0.5 * s),
            eye_charge=0.30 + 0.22 * (0.5 + 0.5 * math.sin(ph + 0.6)),
            whip_charge=0.22,
            phase=ph,
        ))
    return frames


def build_walk8() -> list[Image.Image]:
    """身姿大幅后仰优雅飘掠，双鞭向后拖曳火星！"""
    frames = []
    for i in range(8):
        ph = (i / 8.0) * math.tau
        s = math.sin(ph)
        c = math.cos(ph)
        cx = CENTER_X
        cy = 43.0 + s * 2.0
        w1 = [(cx - 6, cy - 5), (cx - 28, cy - 10 + s * 5), (cx - 48, cy - 2 + c * 6), (cx - 62, cy + 8 + s * 5)]
        w2 = [(cx + 6, cy - 4), (cx - 12, cy + 8 + c * 5), (cx - 32, cy + 16 + s * 6), (cx - 48, cy + 20 + c * 5)]
        frames.append(render_seraph_pose(
            float_y=s * 2.0 - 1.0,
            tilt_deg=14.0 + s * 3.0,
            rib_spread=0.38,
            eye_charge=0.45,
            whip_charge=0.35,
            phase=ph,
            sway_x=-10.0,
            whip1_ctrl=w1,
            whip2_ctrl=w2,
        ))
    return frames


def build_attack14() -> list[Image.Image]:
    """
    14 帧极度大开大合「双鞭极限后张蓄势 + 胸口血瞳十字预警 -> F7 跨屏 94px 双绞骨鞭 Smear 抽击」：
      - F0..F6 : 脊柱向后反仰拉弓、6 根肋骨翼怒放张开、双鞭甩向身后拉满、胸口竖瞳暴亮白金十字星芒！
      - F7     : ★★★ 跨屏抽击判定帧！向前暴烈甩出 94px 巨幅血红炽金双绞裂空骨鞭 Smear + 鞭梢音爆星芒！
      - F8     : 鞭浪残焰激荡 + 音爆红环消散
      - F9..F13: 优雅大弧度甩回收势
    """
    frames = []
    for i in range(14):
        cx = CENTER_X
        if i <= 6:
            # 蓄力段：逐帧把双鞭拉向身后极致！
            u = i / 6.0
            cxo = -u * 10.0
            tilt = -4.0 - u * 24.0
            spread = 0.25 + u * 0.85
            echg = 0.45 + u * 0.55
            wchg = 0.35 + u * 0.65
            ox = cx + cxo
            oy = 44.0 - u * 3.0
            w1 = [(ox - 6, oy - 5), (ox - 26 - u * 18, oy - 18 - u * 12), (ox - 46 - u * 26, oy - 10 - u * 8), (ox - 54 - u * 30, oy + 8)]
            w2 = [(ox + 4, oy - 4), (ox - 14 - u * 20, oy - 12 - u * 8), (ox - 34 - u * 28, oy + 4), (ox - 42 - u * 32, oy + 20)]
            frames.append(render_seraph_pose(
                cx_off=cxo, float_y=-u * 3.0, tilt_deg=tilt, rib_spread=spread,
                eye_charge=echg, whip_charge=wchg, phase=i * 0.6, sway_x=-u * 12.0,
                whip1_ctrl=w1, whip2_ctrl=w2,
            ))
        elif i == 7:
            # F7 ★★★ 跨屏 94px 巨幅裂空抽鞭 Smear 爆发帧！
            ox = cx + 8.0
            oy = 45.0
            w1 = [(ox - 4, oy - 4), (ox + 28, oy - 10), (ox + 60, oy - 2), (ox + 92, oy + 2)]
            w2 = [(ox + 6, oy - 3), (ox + 34, oy + 10), (ox + 66, oy + 4), (ox + 94, oy + 1)]
            frames.append(render_seraph_pose(
                cx_off=8.0, float_y=1.0, tilt_deg=26.0, rib_spread=1.0,
                eye_charge=1.0, whip_charge=1.0, phase=4.5, sway_x=14.0,
                whip1_ctrl=w1, whip2_ctrl=w2,
                whip_smear_cfg=(90.0, 1.0),
            ))
        elif i == 8:
            # F8 鞭浪余威残焰
            ox = cx + 9.0
            oy = 45.5
            w1 = [(ox - 4, oy - 4), (ox + 26, oy - 4), (ox + 58, oy + 4), (ox + 86, oy + 10)]
            w2 = [(ox + 6, oy - 3), (ox + 32, oy + 12), (ox + 62, oy + 8), (ox + 84, oy + 12)]
            frames.append(render_seraph_pose(
                cx_off=9.0, float_y=1.5, tilt_deg=28.0, rib_spread=0.85,
                eye_charge=0.80, whip_charge=0.72, phase=5.1, sway_x=16.0,
                whip1_ctrl=w1, whip2_ctrl=w2,
                whip_smear_cfg=(92.0, 0.52),
            ))
        else:
            # F9..F13: 甩回收势回归悬浮待机
            u = (i - 8) / 5.0
            cxo = (1.0 - u) * 8.0
            tilt = 26.0 * (1.0 - u) + (-4.0) * u
            ox = cx + cxo
            oy = 44.0
            rx = (1.0 - u) * 65.0
            w1 = [(ox - 6, oy - 5), (ox + rx * 0.4 - 16 * u, oy - 6 + 10 * u), (ox + rx * 0.8 - 28 * u, oy + 12), (ox + rx - 22 * u, oy + 24)]
            w2 = [(ox + 6, oy - 4), (ox + rx * 0.45 + 14 * u, oy + 8), (ox + rx * 0.8 + 22 * u, oy + 20), (ox + rx + 14 * u, oy + 28)]
            frames.append(render_seraph_pose(
                cx_off=cxo, float_y=0.0, tilt_deg=tilt, rib_spread=0.80 * (1.0 - u) + 0.25 * u,
                eye_charge=0.7 * (1.0 - u) + 0.3 * u, whip_charge=0.55 * (1.0 - u) + 0.22 * u,
                phase=5.5 + u * 2.0, sway_x=(1.0 - u) * 10.0,
                whip1_ctrl=w1, whip2_ctrl=w2,
            ))
    return frames


def build_hurt5() -> list[Image.Image]:
    poses = [
        render_seraph_pose(cx_off=-4.0, float_y=-2.0, tilt_deg=-16.0, rib_spread=0.65, eye_charge=0.95, sway_x=-8.0),
        render_seraph_pose(cx_off=-7.5, float_y=-4.0, tilt_deg=-24.0, rib_spread=0.90, eye_charge=1.00, sway_x=-14.0),
        render_seraph_pose(cx_off=-6.0, float_y=-3.0, tilt_deg=-18.0, rib_spread=0.75, eye_charge=0.85, sway_x=-10.0),
        render_seraph_pose(cx_off=-2.5, float_y=-1.0, tilt_deg=-10.0, rib_spread=0.45, eye_charge=0.55, sway_x=-4.0),
        render_seraph_pose(cx_off=-0.5, float_y=0.0, tilt_deg=-5.0, rib_spread=0.28, eye_charge=0.38, sway_x=-1.0),
    ]
    poses[1] = lib.apply_hurt_flash(poses[1], "white")
    poses[2] = lib.apply_hurt_flash(poses[2], "crimson")
    return poses


def build_death12() -> list[Image.Image]:
    """胸口巨眼骤然炸开白金猩红十字芒 -> 外翻肋翼与脊柱化灰飘散！"""
    p0 = render_seraph_pose(cx_off=-3.0, float_y=-3.0, tilt_deg=-18.0, rib_spread=0.95, eye_charge=1.0, whip_charge=0.9)
    p1 = render_seraph_pose(cx_off=-4.0, float_y=-5.0, tilt_deg=-22.0, rib_spread=1.15, eye_charge=1.0, whip_charge=1.0)
    p2 = render_seraph_pose(cx_off=-2.0, float_y=-2.0, tilt_deg=-12.0, rib_spread=1.35, eye_charge=1.0, whip_charge=1.0)
    # p2 胸口血瞳十字大爆裂星芒！
    d = ImageDraw.Draw(p2)
    ex, ey = int(CENTER_X - 2), 42
    d.line([(ex - 26, ey), (ex + 26, ey)], fill=lib.EMBER_RED, width=4)
    d.line([(ex, ey - 24), (ex, ey + 24)], fill=lib.EMBER_RED, width=4)
    d.line([(ex - 22, ey), (ex + 22, ey)], fill=lib.EMBER_GOLD, width=2)
    d.line([(ex, ey - 20), (ex, ey + 20)], fill=lib.EMBER_GOLD, width=2)
    d.ellipse([(ex - 7, ey - 7), (ex + 7, ey + 7)], fill=lib.EMBER_WHITE)

    return lib.make_ash_dissolve_frames([p0, p1, p2], n_dissolve_frames=9, seed=707)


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

    # Row 1: Ash标尺 + Idle + Walk + Attack F5(双鞭后张血瞳预警!)
    paste_s(ash_f0, 0.62, 90, 40, rows_y[0])
    paste_s(idle[0], 0.86, 80, 145, rows_y[0])
    paste_s(walk[2], 0.86, 80, 278, rows_y[0])
    paste_s(attack[5], 0.86, 80, 425, rows_y[0])

    # Row 2: Attack F7(跨屏 95px 双绞骨鞭 Smear 爆发!) | F8(鞭浪残焰)
    paste_s(attack[7], 0.86, 80, 130, rows_y[1])
    paste_s(attack[8], 0.86, 80, 355, rows_y[1])

    # Row 3: Hurt F1(白闪) | Death F2(血瞳十字爆裂!) | F4 | F6 | F8(化灰)
    paste_s(hurt[1], 0.86, 80, 56, rows_y[2])
    for k, fi in enumerate((2, 4, 6, 8)):
        paste_s(death[fi], 0.86, 80, 166 + k * 90, rows_y[2])

    out_prev = PREVIEW_DIR / "flayer_seraph_qa_3x.png"
    canvas.resize((cw * 3, ch * 3), Image.NEAREST).save(out_prev)
    print("OK! QA preview saved:", out_prev)


def main():
    idle = build_idle8()
    walk = build_walk8()
    attack = build_attack14()
    hurt = build_hurt5()
    death = build_death12()

    pack_strip(idle, OUT_DIR / "flayer_seraph_idle8.png")
    pack_strip(walk, OUT_DIR / "flayer_seraph_walk8.png")
    pack_strip(attack, OUT_DIR / "flayer_seraph_attack14.png")
    pack_strip(hurt, OUT_DIR / "flayer_seraph_hurt5.png")
    pack_strip(death, OUT_DIR / "flayer_seraph_death12.png")
    build_preview(idle, walk, attack, hurt, death)
    print("OK! Built 5 Flayer Seraph sheets.")


if __name__ == "__main__":
    main()
