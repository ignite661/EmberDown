"""
EmberDown 关底首领「熔炉屠夫 (brute_boss)」32-bit 拆件分层骨骼动画工坊 v2
从主美 32-bit 定妆原画精准绿幕抠图、去溢色、去脚底石板阴影、降采样至 112x96 逻辑画布（净身高 82px），
通过精细分件（披风、后腿、前腿、躯干头盔、持刀右臂）驱动 3 套完整 Boss 动画：
  - brute_boss_walk6.png      (672x96, 6 帧沉重铁甲踏步 + 熔炉核呼吸脉动)
  - brute_boss_telegraph4.png (448x96, 4 帧下沉蓄力预警 + 熔炉白金过载爆燃)
  - brute_boss_charge4.png    (448x96, 4 帧前倾重装冲锋 + 炽刃热浪火星拖尾)
"""

import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
RAW_IMG = ROOT / "Tools" / "raw_cache" / "raw_brute_boss.jpg"
OUT_DIR = ROOT / "Assets" / "Sprites" / "Enemies"
PREVIEW_DIR = ROOT / "Tools" / "raw_cache"

OUT_DIR.mkdir(parents=True, exist_ok=True)
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

W, H = 112, 96
VOID = (14, 10, 20, 255)
EMBER_HOT = (255, 248, 204, 255)
EMBER_GOLD = (255, 198, 66, 255)
EMBER_ORANGE = (242, 106, 28, 255)
EMBER_RED = (188, 38, 28, 255)


def extract_clean_base() -> Image.Image:
    """从原图绿幕抠图 + 去溢绿 + 裁脚底石板阴影，输出 112x96 干净硬像素母版（脚底对齐 y=92）。"""
    im = Image.open(RAW_IMG).convert("RGBA")
    rw, rh = im.size
    arr = np.array(im, dtype=np.float32)
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    green_dom = g - np.maximum(r, b)
    bg_mask = ((green_dom > 28) & (g > 95)) | ((green_dom > 16) & (g > 70) & ((r + b) < g * 1.35))

    out = arr.copy()
    out[bg_mask, 3] = 0

    # Despill 边缘溢绿
    alpha_fg = out[:, :, 3] > 128
    near_bg = np.zeros_like(alpha_fg)
    for dy in (-2, -1, 0, 1, 2):
        for dx in (-2, -1, 0, 1, 2):
            if dx == 0 and dy == 0:
                continue
            near_bg |= np.roll(np.roll(~alpha_fg, dy, axis=0), dx, axis=1)
    edge_fg = alpha_fg & near_bg
    max_rb = np.maximum(out[:, :, 0], out[:, :, 2])
    spill = edge_fg & (out[:, :, 1] > max_rb + 4)
    out[spill, 1] = max_rb[spill]
    out[edge_fg & (green_dom > 8) & (out[:, :, 0] < 45) & (out[:, :, 2] < 45), 3] = 0

    # 精准切除脚底地面石板阴影
    Y, X = np.ogrid[:rh, :rw]
    nx, ny = X / float(rw), Y / float(rh)
    shadow_trim = (
        ((ny > 0.925) & (nx < 0.232)) |
        ((ny > 0.916) & (nx > 0.348) & (nx < 0.588)) |
        ((ny > 0.946) & (nx >= 0.56)) |
        ((ny > 0.925) & (nx > 0.775)) |
        (ny > 0.978)
    )
    out[shadow_trim, 3] = 0

    clean_hi = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")
    cropped = clean_hi.crop(clean_hi.getbbox())
    cw, ch = cropped.size

    target_h = 82
    target_w = int(round(cw * (target_h / float(ch))))
    small = cropped.resize((target_w, target_h), Image.Resampling.BOX)
    sarr = np.array(small)
    mask = sarr[:, :, 3] >= 135
    sarr[~mask] = [0, 0, 0, 0]
    sarr[mask, 3] = 255

    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = (W - target_w) // 2 - 4
    py = 92 - target_h
    part = Image.fromarray(sarr, "RGBA")
    canvas.paste(part, (px, py), part)
    return canvas


def poly_mask(poly) -> Image.Image:
    m = Image.new("L", (W, H), 0)
    ImageDraw.Draw(m).polygon(poly, fill=255)
    return m


def subtract_mask(base_m: Image.Image, sub_m: Image.Image) -> Image.Image:
    a = np.array(base_m, dtype=np.int16) - np.array(sub_m, dtype=np.int16)
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "L")


def cut_part(src: Image.Image, mask: Image.Image) -> Image.Image:
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    out.paste(src, (0, 0), mask)
    return out


def transform_part(
    part: Image.Image,
    pivot: tuple[float, float],
    dx: float = 0.0,
    dy: float = 0.0,
    angle_deg: float = 0.0,
    scale_x: float = 1.0,
    scale_y: float = 1.0,
) -> Image.Image:
    """围绕指定关节枢轴旋转/缩放/平移部件（纯 NEAREST 硬像素变换，零糊边！）。"""
    px, py = pivot
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)

    # PIL Image.transform(AFFINE) 接受输出 -> 输入的逆映射矩阵 (a, b, c, d, e, f)
    # 先把输出像素 (x, y) 移回以 (px+dx, py+dy) 为原点，反向旋转，反向缩放，再加回 (px, py)
    tx, ty = px + dx, py + dy
    inv_sx = 1.0 / scale_x
    inv_sy = 1.0 / scale_y

    a = ca * inv_sx
    b = sa * inv_sx
    c = px - a * tx - b * ty
    d = -sa * inv_sy
    e = ca * inv_sy
    f = py - d * tx - e * ty

    return part.transform((W, H), Image.Transform.AFFINE, (a, b, c, d, e, f), resample=Image.Resampling.NEAREST)


def boost_furnace_glow(img: Image.Image, heat: float) -> Image.Image:
    """
    动态调节熔炉核心、燃烧双目和高温刀锋的炽热强度：
    - heat < 0: 微微压暗呼吸谷值
    - heat > 0: 提亮熔岩红橙像素向金黄/白金炽焰过载爆燃！
    """
    if abs(heat) < 0.02:
        return img
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    a = arr[:, :, 3] > 128
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    # 检测熔岩火光像素（高 R、明显偏红橙黄、非暗红披风）
    is_lava = a & (r > 140) & ((r - b) > 55) & (g > 42)
    if not np.any(is_lava):
        return img

    if heat > 0:
        arr[is_lava, 0] = np.clip(r[is_lava] + 95 * heat, 0, 255)
        arr[is_lava, 1] = np.clip(g[is_lava] + 135 * heat, 0, 255)
        arr[is_lava, 2] = np.clip(b[is_lava] + 150 * (heat ** 1.4), 0, 255)
    else:
        f = 1.0 + heat * 0.45
        arr[is_lava, 0] = np.clip(r[is_lava] * f, 0, 255)
        arr[is_lava, 1] = np.clip(g[is_lava] * (f * 0.92), 0, 255)
        arr[is_lava, 2] = np.clip(b[is_lava] * 0.85, 0, 255)

    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def add_pixel_outline(img: Image.Image, col=VOID) -> Image.Image:
    arr = np.array(img.convert("RGBA"))
    a = arr[:, :, 3] > 128
    dil = a.copy()
    dil[1:, :] |= a[:-1, :]
    dil[:-1, :] |= a[1:, :]
    dil[:, 1:] |= a[:, :-1]
    dil[:, :-1] |= a[:, 1:]
    out = arr.copy()
    out[dil & (~a)] = col
    return Image.fromarray(out, "RGBA")


def build_parts(base: Image.Image):
    """按 4x 标尺精准拆分 5 大部件，确保关节处自然重叠无破洞。"""
    m_cape = poly_mask([(6, 46), (33, 45), (33, 66), (30, 82), (6, 82)])
    m_left_leg = poly_mask([(26, 61), (48, 59), (48, 79), (42, 95), (23, 95), (24, 72)])
    m_right_leg = poly_mask([(55, 56), (73, 56), (75, 92), (54, 92)])
    m_cleaver = poly_mask([(62, 43), (75, 45), (97, 56), (97, 81), (69, 79), (64, 58)])

    # 躯干保留裙摆和双髋上缘（多留一点重叠区防止迈步露缝！）
    full_m = Image.new("L", (W, H), 255)
    m_body = subtract_mask(full_m, m_cape)
    m_body = subtract_mask(m_body, poly_mask([(25, 65), (47, 63), (47, 95), (23, 95)]))
    m_body = subtract_mask(m_body, poly_mask([(56, 62), (75, 62), (75, 95), (55, 95)]))
    m_body = subtract_mask(m_body, poly_mask([(66, 47), (97, 55), (97, 81), (70, 80), (66, 58)]))

    # 补齐双腿髋部上缘一点重叠像素
    m_ll_ext = poly_mask([(26, 57), (49, 56), (48, 79), (42, 95), (23, 95), (24, 72)])
    m_rl_ext = poly_mask([(54, 54), (73, 54), (75, 92), (54, 92)])

    return {
        "cape": cut_part(base, m_cape),
        "left_leg": cut_part(base, m_ll_ext),
        "right_leg": cut_part(base, m_rl_ext),
        "body": cut_part(base, m_body),
        "cleaver": cut_part(base, m_cleaver),
    }


def compose_frame(parts, mode: str, f_idx: int, total: int) -> Image.Image:
    phase = (f_idx / total) * math.tau
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    if mode == "walk":
        bob = -2.0 * abs(math.sin(phase))
        body_dx = math.sin(phase) * 1.2
        body_rot = math.sin(phase) * 2.2

        # 双腿交替迈步（后腿与前腿反相位）
        ll_dx = math.sin(phase) * 5.0
        ll_dy = -max(0.0, math.cos(phase)) * 3.0
        ll_rot = -math.sin(phase) * 10.0

        rl_dx = -math.sin(phase) * 5.0
        rl_dy = -max(0.0, -math.cos(phase)) * 3.0
        rl_rot = math.sin(phase) * 10.0

        cape_rot = -3.0 + math.sin(phase - 0.6) * 6.0
        cape_sx = 1.0 + 0.04 * math.sin(phase)

        arm_rot = math.sin(phase) * 8.0
        arm_dx = body_dx - math.sin(phase) * 1.5
        arm_dy = bob
        heat = 0.22 * math.sin(phase * 2.0)
    elif mode == "telegraph":
        p = f_idx / max(1, total - 1)
        shake = -1.5 if f_idx % 2 == 0 else 1.5
        bob = 2.5 + p * 2.5
        body_dx = -2.0 + shake
        body_rot = -4.0 - p * 4.0

        # 双脚稳固扎马步外扩蹬地
        ll_dx, ll_dy, ll_rot = -3.0, 0.0, 6.0
        rl_dx, rl_dy, rl_rot = 3.0, 0.0, -6.0

        cape_rot = 6.0 + p * 8.0
        cape_sx = 1.06 + p * 0.08

        # 巨刀向后上方大幅蓄力抬起（绝不挡头盔！）
        arm_rot = -18.0 - p * 18.0
        arm_dx = body_dx - 1.0
        arm_dy = bob - p * 3.0
        heat = 0.55 + 0.45 * ((f_idx + 1) % 2)
    else:  # charge
        bob = -1.8 * abs(math.sin(phase)) + 2.5
        body_dx = 4.0
        body_rot = 8.0 + math.sin(phase) * 1.8

        ll_dx = math.sin(phase) * 8.5 - 2.0
        ll_dy = -max(0.0, math.cos(phase)) * 4.5
        ll_rot = -math.sin(phase) * 16.0

        rl_dx = -math.sin(phase) * 8.5 + 2.0
        rl_dy = -max(0.0, -math.cos(phase)) * 4.5
        rl_rot = math.sin(phase) * 16.0

        cape_rot = 14.0 + math.sin(phase) * 5.0
        cape_sx = 1.18

        # 巨刀平推前顶，充满破阵冲击感（完整留在 112x96 画布内！）
        arm_rot = -14.0 + math.sin(phase) * 4.0
        arm_dx = body_dx + 3.5
        arm_dy = bob - 1.5
        heat = 0.88

    # --- 1. 冲锋热浪残影（错落长短的炽焰风流与余烬拖尾，位于角色后方）---
    if mode == "charge":
        dr_bg = ImageDraw.Draw(canvas)
        streaks = [
            (22, 16, 30, EMBER_ORANGE),
            (35, 10, 26, EMBER_RED),
            (49, 14, 34, EMBER_GOLD),
            (63, 8, 28, EMBER_ORANGE),
            (78, 18, 32, EMBER_RED),
        ]
        for idx, (sy, x0, x1, col) in enumerate(streaks):
            jitter_x = ((f_idx * 5 + idx * 7) % 9) - 4
            jitter_y = ((f_idx + idx) % 3) - 1
            a0 = max(2, x0 + jitter_x)
            a1 = max(a0 + 5, x1 + jitter_x)
            yy = sy + jitter_y
            dr_bg.line([(a0, yy), (a1, yy)], fill=col)
            if idx % 2 == 0:
                dr_bg.line([(a0 + 4, yy), (a1, yy)], fill=EMBER_GOLD)
                dr_bg.point((max(2, a0 - 3), yy), fill=EMBER_ORANGE)

    # --- 2. 按深度顺序合成部件 ---
    p_cape = transform_part(parts["cape"], pivot=(31, 49), dx=body_dx, dy=bob, angle_deg=cape_rot, scale_x=cape_sx)
    p_ll = transform_part(parts["left_leg"], pivot=(38, 60), dx=ll_dx, dy=ll_dy, angle_deg=ll_rot)
    p_rl = transform_part(parts["right_leg"], pivot=(61, 58), dx=rl_dx, dy=rl_dy, angle_deg=rl_rot)
    p_body = transform_part(parts["body"], pivot=(52, 54), dx=body_dx, dy=bob, angle_deg=body_rot)
    p_arm = transform_part(parts["cleaver"], pivot=(66, 51), dx=arm_dx, dy=arm_dy, angle_deg=arm_rot)

    canvas.alpha_composite(p_cape)
    canvas.alpha_composite(p_ll)
    canvas.alpha_composite(p_rl)
    canvas.alpha_composite(p_body)
    canvas.alpha_composite(p_arm)

    # --- 3. 熔炉火核/双目/炽刃动态发光强化 ---
    canvas = boost_furnace_glow(canvas, heat)

    # --- 4. 干净 1px 黑曜外描边收口 ---
    canvas = add_pixel_outline(canvas, VOID)

    # --- 5. 活体熔炉飘浮火星粒子 ---
    dr = ImageDraw.Draw(canvas)
    if mode == "walk":
        sparks = [(44 + (f_idx * 5) % 18, 34 - f_idx * 3), (78 + (f_idx * 3) % 10, 62 - (f_idx % 3) * 4)]
        for idx, (sx, sy) in enumerate(sparks):
            if 2 <= sx < W - 2 and 2 <= sy < H - 2:
                dr.point((sx, sy), fill=EMBER_GOLD if idx == 0 else EMBER_ORANGE)
    elif mode == "telegraph":
        # 蓄力爆燃：胸口与刀刃向四周迸射炽亮白金/金橙火星！
        for k in range(9):
            ang = phase + k * 0.72
            rad = 18 + (k % 3) * 9 + f_idx * 2
            sx = int(56 + math.cos(ang) * rad)
            sy = int(42 + math.sin(ang) * rad * 0.85)
            if 2 <= sx < W - 2 and 2 <= sy < H - 2:
                col = EMBER_HOT if k % 3 == 0 else (EMBER_GOLD if k % 2 == 0 else EMBER_ORANGE)
                dr.rectangle((sx, sy, sx + 1, sy + 1), fill=col)
    else:  # charge
        # 冲锋：头盔双目与炽刃向后拉出余烬火点
        for k in range(8):
            sx = int(10 + (k * 13 + f_idx * 17) % 86)
            sy = int(18 + (k * 11 + f_idx * 5) % 62)
            col = EMBER_HOT if k % 3 == 0 else (EMBER_GOLD if k % 2 == 0 else EMBER_ORANGE)
            dr.rectangle((sx, sy, sx + 1, sy), fill=col)

    return canvas


def build_boss():
    base = extract_clean_base()
    parts = build_parts(base)

    walk_frames = [compose_frame(parts, "walk", i, 6) for i in range(6)]
    tele_frames = [compose_frame(parts, "telegraph", i, 4) for i in range(4)]
    charge_frames = [compose_frame(parts, "charge", i, 4) for i in range(4)]

    def save_sheet(frames, filename):
        sheet = Image.new("RGBA", (W * len(frames), H), (0, 0, 0, 0))
        for i, fr in enumerate(frames):
            sheet.paste(fr, (i * W, 0), fr)
        sheet.save(OUT_DIR / filename)
        return sheet

    s_walk = save_sheet(walk_frames, "brute_boss_walk6.png")
    s_tele = save_sheet(tele_frames, "brute_boss_telegraph4.png")
    s_charge = save_sheet(charge_frames, "brute_boss_charge4.png")

    # 生成全员实机同框对比预览图！
    hero_sheet = Image.open(ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle6.png").convert("RGBA")
    hero_scaled = hero_sheet.crop((0, 0, 96, 96)).resize((72, 72), Image.NEAREST)
    z_walk = Image.open(OUT_DIR / "zombie_melee_walk8.png").convert("RGBA")
    g_fly = Image.open(OUT_DIR / "skeleton_ranged_fly4.png").convert("RGBA")

    canvas = Image.new("RGBA", (680, 325), (26, 21, 34, 255))
    dr = ImageDraw.Draw(canvas)
    for ry in (104, 210, 314):
        dr.line([(8, ry), (672, ry)], fill=(70, 50, 78, 255))

    # Row 1: 主角 vs 焦炭骸骨 vs 灰烬提灯灵 vs 熔炉屠夫（走 / 蓄 / 冲）
    canvas.paste(hero_scaled, (10, 104 - 69), hero_scaled)
    z0 = z_walk.crop((0, 0, 48, 56)).resize((int(48 * 1.15), int(56 * 1.15)), Image.NEAREST)
    canvas.paste(z0, (86, 104 - int(54 * 1.15)), z0)
    g0 = g_fly.crop((0, 0, 48, 68)).resize((int(48 * 0.96), int(68 * 0.96)), Image.NEAREST)
    canvas.paste(g0, (148, 104 - 64), g0)
    canvas.paste(walk_frames[0], (210, 104 - 92), walk_frames[0])
    canvas.paste(tele_frames[3], (340, 104 - 92), tele_frames[3])
    canvas.paste(charge_frames[1], (470, 104 - 92), charge_frames[1])

    # Row 2: Walk 6 frames
    canvas.paste(s_walk, (4, 210 - 92), s_walk)

    # Row 3: Telegraph 4 frames + Charge 2 frames
    canvas.paste(s_tele, (4, 314 - 92), s_tele)
    canvas.paste(charge_frames[0], (456, 314 - 92), charge_frames[0])
    canvas.paste(charge_frames[2], (566, 314 - 92), charge_frames[2])

    prev = canvas.resize((canvas.width * 2, canvas.height * 2), Image.NEAREST)
    out_prev = PREVIEW_DIR / "brute_boss_v2_preview_2x.png"
    prev.save(out_prev)
    print("OK! Saved v2 Furnace Butcher sheets and preview:", out_prev)


if __name__ == "__main__":
    build_boss()
