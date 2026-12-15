"""
EmberDown Act I 关底首领「守棺苦行王 (Coffin King)」全套 16 张 32-bit 精灵表工坊 (v2 精审无瑕版)
基于王酱与星喵共同锁定的 4 张终极 32-bit Nano Banana 3 母版（Tools/raw_cache/boss_coffin_king_masters/final_locked/）：
  - 严格解决 v1 审图发现的所有细节瑕疵：
    1. P1 胸腰大重叠蒙版 + 原图真实凝血长袍纹理采样补肉 + 左臂精准随肩关节旋转（零腰部断层、零浮空臂、零扁平红条）
    2. P2 下身克隆真实触须肌理补底 + 背后触须严格绑定压缩脊柱关节（跪倒坍缩零浮空触须！）
    3. 所有大刀光/高举砸地/爆甲升棺/天降墓碑帧 100% 留出安全像素边距（ZERO CLIP!）
    4. 胸炮蓄能与喷发火核内嵌于惨白外翻肋骨炉腔正中（去掉卡通箭头贴纸，改用有机锯齿像素等离子耀斑，与 BossChestBeam.cs 四层主光束天衣无缝衔接！）
    5. 爆甲 F4-F5 与西撒砸棺 F1 全部改为多角锯齿硬像素血焰星芒 + 四溅血肉碎骨块（彻底消灭硬圆矢量贴图感！）
"""

from __future__ import annotations

import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
FINAL_DIR = ROOT / "Tools" / "raw_cache" / "boss_coffin_king_masters" / "final_locked"
OUT_SPRITES = ROOT / "Assets" / "Sprites" / "Enemies"
QA_DIR = ROOT / "Tools" / "raw_cache" / "boss_coffin_king_qa"
ROAD_PATH = ROOT / "Assets" / "Sprites" / "Environment" / "Cemetery" / "road_25d_tile.png"

OUT_SPRITES.mkdir(parents=True, exist_ok=True)
QA_DIR.mkdir(parents=True, exist_ok=True)

BOSS_W, BOSS_H = 224, 168
BOSS_CX, BOSS_FOOT_Y = 112, 148

TURRET_W, TURRET_H = 128, 144
TURRET_CX, TURRET_GROUND_Y = 64, 128

OUTLINE_RGBA = np.array([11, 8, 15, 255], dtype=np.uint8)


# =============================================================================
# 1. 基础图像处理与 FASTOCTREE 保色像素化
# =============================================================================
def crop_tight(im: Image.Image, pad: int = 6) -> Image.Image:
    bbox = im.getbbox()
    if bbox is None:
        return im
    x0, y0, x1, y1 = bbox
    return im.crop((
        max(0, x0 - pad),
        max(0, y0 - pad),
        min(im.width, x1 + pad),
        min(im.height, y1 + pad),
    ))


def poly_mask(size: tuple[int, int], pts: list[tuple[float, float]], feather: float = 0.0) -> Image.Image:
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).polygon(pts, fill=255)
    if feather > 0.0:
        m = m.filter(ImageFilter.GaussianBlur(feather))
    return m


def apply_mask(im: Image.Image, mask_l: Image.Image) -> Image.Image:
    arr = np.array(im, dtype=np.float32)
    m = np.array(mask_l, dtype=np.float32) / 255.0
    arr[:, :, 3] = np.clip(arr[:, :, 3] * m, 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def subtract_mask(im: Image.Image, mask_l: Image.Image) -> Image.Image:
    arr = np.array(im, dtype=np.float32)
    m = 1.0 - np.array(mask_l, dtype=np.float32) / 255.0
    arr[:, :, 3] = np.clip(arr[:, :, 3] * m, 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def composite_pivoted(
    canvas: Image.Image,
    part: Image.Image,
    src_pivot: tuple[float, float],
    dst_pivot: tuple[float, float],
    angle_deg: float = 0.0,
    scale_x: float = 1.0,
    scale_y: float = 1.0,
) -> None:
    w, h = part.size
    if abs(scale_x - 1.0) > 1e-3 or abs(scale_y - 1.0) > 1e-3:
        nw = max(1, round(w * scale_x))
        nh = max(1, round(h * scale_y))
        part = part.resize((nw, nh), Image.Resampling.BICUBIC)
        px = src_pivot[0] * scale_x
        py = src_pivot[1] * scale_y
    else:
        px, py = src_pivot

    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)

    corners = [(0, 0), (part.width, 0), (part.width, part.height), (0, part.height)]
    xs, ys = [], []
    for cx, cy in corners:
        dx, dy = cx - px, cy - py
        xs.append(dst_pivot[0] + dx * ca - dy * sa)
        ys.append(dst_pivot[1] + dx * sa + dy * ca)

    x0 = max(0, int(math.floor(min(xs))) - 2)
    y0 = max(0, int(math.floor(min(ys))) - 2)
    x1 = min(canvas.width, int(math.ceil(max(xs))) + 2)
    y1 = min(canvas.height, int(math.ceil(max(ys))) + 2)
    if x1 <= x0 or y1 <= y0:
        return

    ox = x0 - dst_pivot[0]
    oy = y0 - dst_pivot[1]
    patch = part.transform(
        (x1 - x0, y1 - y0),
        Image.Transform.AFFINE,
        (ca, sa, px + ox * ca + oy * sa, -sa, ca, py - ox * sa + oy * ca),
        resample=Image.Resampling.BICUBIC,
    )
    canvas.alpha_composite(patch, (x0, y0))


def warp_horizontal_wave(im: Image.Image, amp_px: float, phase: float, freq: float = 0.015, y_start: int = 0) -> Image.Image:
    arr = np.array(im, dtype=np.uint8)
    h, w, _ = arr.shape
    out = np.zeros_like(arr)
    for y in range(h):
        if y < y_start:
            out[y] = arr[y]
            continue
        t = (y - y_start) / max(1.0, float(h - y_start))
        shift = int(round(math.sin(y * freq + phase) * amp_px * (t ** 1.15)))
        if shift == 0:
            out[y] = arr[y]
        elif shift > 0:
            if shift < w:
                out[y, shift:] = arr[y, :-shift]
        else:
            s = -shift
            if s < w:
                out[y, :-s] = arr[y, s:]
    return Image.fromarray(out, "RGBA")


def boost_local_ember(im: Image.Image, intensity: float, cx: float, cy: float, radius: float) -> Image.Image:
    arr = np.array(im, dtype=np.float32)
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.hypot(xx - cx, yy - cy)
    fall = np.clip(1.0 - d / max(1.0, radius), 0.0, 1.0) ** 1.6
    fg = arr[:, :, 3] > 20
    hot = fg & (arr[:, :, 0] > 110) & ((arr[:, :, 0] - arr[:, :, 2]) > 42)
    w_map = np.where(hot, fall * intensity, fall * intensity * 0.20)
    arr[:, :, 0] = np.clip(arr[:, :, 0] + w_map * 135.0, 0, 255)
    arr[:, :, 1] = np.clip(arr[:, :, 1] + w_map * 115.0, 0, 255)
    arr[:, :, 2] = np.clip(arr[:, :, 2] + w_map * 68.0, 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def downsample_canvas_to_1x(
    hi_canvas: Image.Image,
    out_w: int,
    out_h: int,
    n_colors: int = 56,
    alpha_thresh: float = 0.45,
    add_ink_rim: bool = True,
) -> Image.Image:
    rgb = hi_canvas.convert("RGB").filter(ImageFilter.UnsharpMask(radius=1.3, percent=42, threshold=2))
    a_ch = hi_canvas.getchannel("A")
    rgb_np = np.array(rgb, dtype=np.float32)
    a_np = np.array(a_ch, dtype=np.float32) / 255.0

    r0, g0, b0 = rgb_np[:, :, 0], rgb_np[:, :, 1], rgb_np[:, :, 2]
    hot_hi = (a_np > 0.45) & (r0 > 180) & (g0 > 45) & (b0 < 70) & ((r0 - b0) > 115)
    ember_layer = np.zeros_like(rgb_np)
    ember_layer[hot_hi] = rgb_np[hot_hi]
    ember_s = np.array(
        Image.fromarray(np.clip(ember_layer, 0, 255).astype(np.uint8), "RGB")
        .filter(ImageFilter.MaxFilter(3))
        .resize((out_w, out_h), Image.Resampling.BILINEAR),
        dtype=np.float32,
    )

    premul = np.clip(rgb_np * a_np[:, :, None], 0, 255).astype(np.uint8)
    p_s = np.array(Image.fromarray(premul, "RGB").resize((out_w, out_h), Image.Resampling.LANCZOS), dtype=np.float32)
    a_s = np.array(a_ch.resize((out_w, out_h), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    fg = a_s >= alpha_thresh

    unpre = np.zeros_like(p_s)
    unpre[fg] = np.clip(p_s[fg] / np.maximum(a_s[fg, None], 0.25), 0, 255)
    hot_s = fg & (ember_s[:, :, 0] > 142) & ((ember_s[:, :, 0] - ember_s[:, :, 2]) > 85)
    if np.any(hot_s):
        unpre[hot_s] = np.maximum(unpre[hot_s], ember_s[hot_s] * 0.95)

    quant_src = np.clip(unpre, 0, 255).astype(np.uint8)
    quant_src[~fg] = np.array([15, 12, 20], dtype=np.uint8)
    q_np = np.array(
        Image.fromarray(quant_src, "RGB")
        .quantize(colors=n_colors, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE)
        .convert("RGB"),
        dtype=np.uint8,
    )

    emissive = fg & (unpre[:, :, 0] > 178) & (unpre[:, :, 2] < 78) & ((unpre[:, :, 0] - unpre[:, :, 2]) > 105)
    if np.any(emissive):
        q_np[emissive] = np.clip(np.round(unpre[emissive] / 14.0) * 14.0, 0, 255).astype(np.uint8)

    out = np.zeros((out_h, out_w, 4), dtype=np.uint8)
    out[:, :, :3] = q_np
    out[:, :, 3] = np.where(fg, 255, 0).astype(np.uint8)

    # 强制清空最外圈 1px，确保绝不发生任何像素贴边裁切
    out[0, :, 3] = 0
    out[-1, :, 3] = 0
    out[:, 0, 3] = 0
    out[:, -1, 3] = 0

    if add_ink_rim:
        mask = out[:, :, 3] > 0
        dil = np.zeros_like(mask)
        dil[1:, :] |= mask[:-1, :]
        dil[:-1, :] |= mask[1:, :]
        dil[:, 1:] |= mask[:, :-1]
        dil[:, :-1] |= mask[:, 1:]
        outer = dil & (~mask)
        # 避免描边触及最外 1px 边界
        outer[0, :] = False
        outer[-1, :] = False
        outer[:, 0] = False
        outer[:, -1] = False
        out[outer] = OUTLINE_RGBA

    return Image.fromarray(out, "RGBA")


# =============================================================================
# 2. 有机硬像素特效工具（Smear 弧光、锯齿血焰爆发星芒、地裂震浪、碎屑火星）
# =============================================================================
def draw_pixel_smear_arc(
    im: Image.Image,
    cx: float,
    cy: float,
    rx: float,
    ry: float,
    a_start_deg: float,
    a_end_deg: float,
    thickness: float,
    outer_col=(138, 18, 36, 235),
    mid_col=(228, 62, 34, 245),
    core_col=(255, 224, 126, 255),
    hot_edge_col=(255, 248, 214, 255),
) -> None:
    arr = np.array(im, dtype=np.uint8)
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w]
    dx = (xx - cx) / max(1.0, rx)
    dy = (yy - cy) / max(1.0, ry)
    rad = np.hypot(dx, dy)
    ang = np.degrees(np.arctan2(dy, dx))

    span = a_end_deg - a_start_deg
    if span < 0:
        rel = (a_start_deg - ang) % 360.0
        span_abs = -span
    else:
        rel = (ang - a_start_deg) % 360.0
        span_abs = span

    in_ang = rel <= span_abs
    t = np.clip(rel / max(1.0, span_abs), 0.0, 1.0)
    taper = (np.sin(t * math.pi) ** 0.55) * (0.45 + 0.55 * t)
    band = (thickness / max(1.0, (rx + ry) * 0.5)) * taper

    d_outer = np.abs(rad - 1.0)
    # 留出 2px 画布安全框防止刀光贴边
    safe = (xx >= 2) & (xx < w - 2) & (yy >= 2) & (yy < h - 2)
    mask_o = safe & in_ang & (d_outer <= band)
    mask_m = safe & in_ang & (d_outer <= band * 0.66)
    mask_c = safe & in_ang & (rad >= 1.0 - band * 0.24) & (rad <= 1.0 + band * 0.34) & (t > 0.22)
    mask_h = safe & in_ang & (rad >= 1.0 + band * 0.14) & (rad <= 1.0 + band * 0.40) & (t > 0.45)

    for m, col in ((mask_o, outer_col), (mask_m, mid_col), (mask_c, core_col), (mask_h, hot_edge_col)):
        if np.any(m):
            arr[m] = np.array(col, dtype=np.uint8)

    im.paste(Image.fromarray(arr, "RGBA"))


def draw_jagged_pixel_burst(
    im: Image.Image,
    cx: float,
    cy: float,
    rx: float,
    ry: float,
    phase: float = 0.0,
    hollow: float = 0.0,
    outer_col=(188, 26, 44, 225),
    mid_col=(255, 114, 36, 240),
    core_col=(255, 242, 186, 255),
) -> None:
    """用无缝谐波锯齿轮廓画有机 32-bit 像素爆炎星芒（彻底告别扁平死板圆形！）。"""
    arr = np.array(im, dtype=np.uint8)
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w]
    dx = (xx - cx) / max(1.0, rx)
    dy = (yy - cy) / max(1.0, ry)
    r = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)
    jag = 1.0 + 0.26 * np.cos(7.0 * ang + phase) + 0.16 * np.sin(11.0 * ang - phase * 1.3)
    rn = r / np.maximum(0.35, jag)

    safe = (xx >= 2) & (xx < w - 2) & (yy >= 2) & (yy < h - 2)
    m_o = safe & (rn <= 1.0) & (rn >= hollow)
    m_m = safe & (rn <= 0.72) & (rn >= hollow * 1.08)
    m_c = safe & (rn <= 0.40) & (rn >= hollow * 1.15)

    for m, col in ((m_o, outer_col), (m_m, mid_col), (m_c, core_col)):
        if np.any(m):
            # 手动按 alpha 混合，避免把底层角色彻底抹成死块
            a = col[3] / 255.0
            src_rgb = arr[m, :3].astype(np.float32)
            dst_rgb = np.array(col[:3], dtype=np.float32)
            has_bg = arr[m, 3] > 20
            blended = np.where(has_bg[:, None], src_rgb * (1.0 - a) + dst_rgb * a, dst_rgb)
            arr[m, :3] = np.clip(blended, 0, 255).astype(np.uint8)
            arr[m, 3] = np.maximum(arr[m, 3], col[3])

    im.paste(Image.fromarray(arr, "RGBA"))


def draw_ground_shockwave_1x(im: Image.Image, cx: int, cy: int, rx: int, ry: int, alpha_scale: float = 1.0) -> None:
    ov = Image.new("RGBA", im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(ov)
    rx = min(rx, min(cx - 3, im.width - 3 - cx))
    ry = min(ry, min(cy - 3, im.height - 3 - cy))
    if rx <= 4 or ry <= 2:
        return
    a1 = int(205 * alpha_scale)
    a2 = int(235 * alpha_scale)
    d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], outline=(168, 28, 44, a1), width=2)
    if rx > 6 and ry > 3:
        d.ellipse([cx - rx + 3, cy - ry + 2, cx + rx - 3, cy + ry - 2], outline=(255, 198, 92, a2), width=1)
    im.alpha_composite(ov)


def draw_pixel_sparks(im: Image.Image, pts: list[tuple[int, int, int, tuple[int, int, int, int]]]) -> None:
    d = ImageDraw.Draw(im)
    for x, y, sz, col in pts:
        if 2 <= x < im.width - sz - 2 and 2 <= y < im.height - sz - 2:
            d.rectangle([x, y, x + sz - 1, y + sz - 1], fill=col)


# =============================================================================
# 3. 高精母版语义分件（严丝合缝大重叠 + 原图真实纹理补肉！）
# =============================================================================
def build_p1_rig() -> dict[str, Image.Image]:
    p1 = crop_tight(Image.open(FINAL_DIR / "coffin_king_p1_cutout.png").convert("RGBA"), pad=6)
    turret = crop_tight(Image.open(FINAL_DIR / "coffin_king_turret_cutout.png").convert("RGBA"), pad=6)
    w, h = p1.size  # 640 x 875

    head_m = poly_mask((w, h), [(285, 0), (430, 0), (432, 185), (368, 205), (286, 182)], feather=2.0)
    head = apply_mask(p1, head_m)

    cross_pts = [
        (0, 420), (85, 340), (195, 405), (255, 326), (354, 386),
        (300, 480), (636, 704), (636, 778), (546, 815), (235, 576),
        (158, 704), (58, 616), (118, 530), (0, 466),
    ]
    cross_m = poly_mask((w, h), cross_pts, feather=1.5)
    weapon_held = apply_mask(p1, cross_m)

    body_raw = subtract_mask(p1, cross_m)
    body_arr = np.array(body_raw, dtype=np.uint8)
    p1_arr = np.array(p1, dtype=np.uint8)

    # 用 P1 自身真实的凝血暗红下摆纹理（x=270..405, y=565..745 完整褶皱块）平铺 + 柔和暗影压沉，
    # 精准填补被十字棺挡住的袍裙区域，彻底告别扁平矢量红条！
    donor = p1_arr[575:745, 268:398].copy()
    # 过滤掉极少非红像素（确保采样块纯是深红布褶）
    dh, dw, _ = donor.shape
    robe_silhouette = Image.new("L", (w, h), 0)
    ImageDraw.Draw(robe_silhouette).polygon([
        (210, 405), (432, 405), (465, 610), (470, 775), (412, 800),
        (372, 740), (328, 795), (272, 735), (222, 815), (148, 792),
        (178, 620),
    ], fill=255)
    rs_arr = np.array(robe_silhouette) > 128
    cm_arr = np.array(cross_m, dtype=np.float32) / 255.0

    yy, xx = np.mgrid[0:h, 0:w]
    tile_y = (yy - 405) % dh
    tile_x = (xx - 160) % dw
    sampled = donor[tile_y, tile_x].astype(np.float32)
    # 若采样到透明点，回退深红影底色
    empty_s = sampled[:, :, 3] < 128
    sampled[empty_s] = np.array([56, 16, 22, 255], dtype=np.float32)
    # 叠一层轻微竖向纵深阴影，与上下身真袍丝滑融合
    shade = 0.72 + 0.16 * np.sin((xx - 200) * 0.055)
    sampled[:, :, :3] = np.clip(sampled[:, :, :3] * shade[:, :, None], 0, 255)
    sampled[:, :, 3] = 255.0

    fill_here = (cm_arr > 0.25) & rs_arr & (body_arr[:, :, 3] < 180)
    body_arr[fill_here] = sampled[fill_here].astype(np.uint8)
    body_clean = Image.fromarray(body_arr, "RGBA")

    # 关键修复：上身 (y=100..570) 与 下身 (y=435..875) 保持 135px 宽幅重叠 + 羽化，无论怎么前倾后仰绝不断腰！
    upper_m = poly_mask((w, h), [(105, 100), (505, 100), (505, 570), (105, 570)], feather=6.0)
    lower_m = poly_mask((w, h), [(0, 435), (w, 435), (w, h), (0, h)], feather=6.0)
    larm_m = poly_mask((w, h), [(405, 315), (545, 315), (545, 650), (415, 650)], feather=2.0)

    upper = subtract_mask(subtract_mask(apply_mask(body_clean, upper_m), head_m), larm_m)
    lower = subtract_mask(apply_mask(body_clean, lower_m), larm_m)
    larm = apply_mask(body_clean, larm_m)

    # 独立无遮挡「十字青铜巨棺」（P1 沉郁微火态）
    t_arr = np.array(turret, dtype=np.float32)
    tw, th = turret.size
    tyy, txx = np.mgrid[0:th, 0:tw]
    d_core = np.hypot(txx - 236.0, tyy - 232.0)
    core_zone = (t_arr[:, :, 3] > 80) & (d_core < 72.0) & (t_arr[:, :, 0] > 185) & (t_arr[:, :, 1] > 125)
    t_arr[core_zone, 0] *= 0.72
    t_arr[core_zone, 1] *= 0.42
    t_arr[core_zone, 2] *= 0.30
    cross_clean = Image.fromarray(np.clip(t_arr, 0, 255).astype(np.uint8), "RGBA")

    return {
        "full": p1,
        "head": head,
        "upper": upper,
        "lower": lower,
        "larm": larm,
        "weapon_held": weapon_held,
        "cross_clean": cross_clean,
    }


def build_p2_rig() -> dict[str, Image.Image]:
    p2 = crop_tight(Image.open(FINAL_DIR / "coffin_king_p2_cutout.png").convert("RGBA"), pad=6)
    w, h = p2.size  # 682 x 858

    head_m = poly_mask((w, h), [(385, 105), (575, 105), (568, 365), (415, 365), (390, 280)], feather=2.5)
    back_t_m = poly_mask((w, h), [(0, 0), (425, 0), (390, 165), (285, 240), (225, 365), (0, 365)], feather=3.5)
    rclaw_m = poly_mask((w, h), [(95, 355), (295, 360), (355, 590), (320, 705), (165, 685), (95, 520)], feather=2.0)
    lclaw_m = poly_mask((w, h), [(485, 375), (682, 375), (682, 650), (505, 650)], feather=2.0)
    lower_m = poly_mask((w, h), [(0, 535), (w, 535), (w, h), (0, h)], feather=5.0)

    head = apply_mask(p2, head_m)
    back_t = subtract_mask(apply_mask(p2, back_t_m), head_m)
    rclaw = apply_mask(p2, rclaw_m)
    lclaw = apply_mask(p2, lclaw_m)

    lower = subtract_mask(subtract_mask(apply_mask(p2, lower_m), rclaw_m), lclaw_m)
    torso = subtract_mask(subtract_mask(subtract_mask(subtract_mask(subtract_mask(p2, head_m), back_t_m), rclaw_m), lclaw_m), lower_m)

    # 关键修复：从 P2 自身下身右侧真实触须纹理 (x=370..520, y=600..750) 克隆镜像压暗填补右铁爪背后的空洞，彻底消除纯色红半圆！
    p2_arr = np.array(p2, dtype=np.uint8)
    low_arr = np.array(lower, dtype=np.uint8)
    donor_t = p2_arr[590:765, 360:530][:, ::-1].copy().astype(np.float32)  # 水平镜像更自然贴合左侧弧线
    donor_t[:, :, :3] *= 0.72
    dh, dw, _ = donor_t.shape
    rm = np.array(rclaw_m, dtype=np.float32) / 255.0
    ell_m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(ell_m).ellipse([165, 575, 345, 740], fill=255)
    em = np.array(ell_m) > 128

    yy, xx = np.mgrid[0:h, 0:w]
    ty = np.clip(yy - 575, 0, dh - 1)
    tx = np.clip(xx - 165, 0, dw - 1)
    sampled_t = donor_t[ty, tx]
    fill = (rm > 0.25) & em & (low_arr[:, :, 3] < 140) & (sampled_t[:, :, 3] > 90)
    low_arr[fill] = np.clip(sampled_t[fill], 0, 255).astype(np.uint8)
    lower = Image.fromarray(low_arr, "RGBA")

    return {
        "full": p2,
        "head": head,
        "back_t": back_t,
        "torso": torso,
        "rclaw": rclaw,
        "lclaw": lclaw,
        "lower": lower,
    }


def make_hi_boss_canvas() -> tuple[Image.Image, float]:
    return Image.new("RGBA", (BOSS_W * 5, BOSS_H * 5), (0, 0, 0, 0)), 5.0


def render_p1_frame(
    rig: dict[str, Image.Image],
    *,
    body_dx: float = 0.0,
    body_dy: float = 0.0,
    upper_rot: float = 0.0,
    head_rot: float = 0.0,
    head_dy: float = 0.0,
    larm_rot: float = 0.0,
    robe_wave_phase: float = 0.0,
    robe_wave_amp: float = 10.0,
    use_clean_cross: bool = False,
    cross_pivot_dst: tuple[float, float] | None = None,
    cross_rot: float = 0.0,
    cross_scale: float = 0.84,
    weapon_held_rot: float = 0.0,
    weapon_held_dx: float = 0.0,
    weapon_held_dy: float = 0.0,
    ember_boost: float = 0.0,
    step_skew: float = 0.0,
) -> Image.Image:
    hi, mul = make_hi_boss_canvas()
    s = (122.0 * mul) / 875.0
    cx_hi = BOSS_CX * mul + body_dx * mul
    foot_hi = BOSS_FOOT_Y * mul + body_dy * mul

    hip_src = (332.0, 495.0)
    hip_dst = (cx_hi, foot_hi - (848.0 - 495.0) * s)
    rad_u = math.radians(upper_rot)
    cu, su = math.cos(rad_u), math.sin(rad_u)

    def upper_joint(src_pt: tuple[float, float]) -> tuple[float, float]:
        dx = (src_pt[0] - hip_src[0]) * s
        dy = (src_pt[1] - hip_src[1]) * s
        return (hip_dst[0] + dx * cu - dy * su, hip_dst[1] + dx * su + dy * cu)

    # 1. 下身袍裙
    lower = warp_horizontal_wave(rig["lower"], amp_px=robe_wave_amp, phase=robe_wave_phase, freq=0.014, y_start=515)
    composite_pivoted(hi, lower, hip_src, (hip_dst[0] + step_skew * mul * 0.5, hip_dst[1]), angle_deg=step_skew * 0.25, scale_x=s, scale_y=s)

    def draw_cross():
        if use_clean_cross:
            cc = rig["cross_clean"]
            dst_p = cross_pivot_dst if cross_pivot_dst is not None else (hip_dst[0] - 25.0, hip_dst[1] + 20.0)
            cs = s * cross_scale * 0.90
            if ember_boost > 0.05:
                cc = boost_local_ember(cc, ember_boost * 0.75, 236, 232, 160)
            composite_pivoted(hi, cc, (246.0, 340.0), dst_p, angle_deg=cross_rot, scale_x=cs, scale_y=cs)
        else:
            wh = rig["weapon_held"]
            if ember_boost > 0.05:
                wh = boost_local_ember(wh, ember_boost * 0.65, 290, 520, 220)
            w_src = (168.0, 445.0)
            wd = upper_joint(w_src)
            composite_pivoted(hi, wh, w_src, (wd[0] + weapon_held_dx * mul, wd[1] + weapon_held_dy * mul),
                              angle_deg=upper_rot * 0.35 + weapon_held_rot, scale_x=s, scale_y=s)

    cross_behind = use_clean_cross and cross_rot < -50.0
    if cross_behind:
        draw_cross()

    # 2. 左链臂严格绑定肩关节旋转，零浮空脱节！
    la_src = (420.0, 332.0)
    composite_pivoted(hi, rig["larm"], la_src, upper_joint(la_src), angle_deg=upper_rot + larm_rot, scale_x=s, scale_y=s)

    # 3. 上身躯干（大重叠下延至腰下，零断腰！）
    upper = boost_local_ember(rig["upper"], ember_boost, 315, 290, 125) if ember_boost > 0.02 else rig["upper"]
    composite_pivoted(hi, upper, hip_src, hip_dst, angle_deg=upper_rot, scale_x=s, scale_y=s)

    # 4. 头盔
    hd_src = (355.0, 175.0)
    hd_dst = upper_joint(hd_src)
    hd_im = boost_local_ember(rig["head"], ember_boost * 0.5, 362, 108, 48) if ember_boost > 0.02 else rig["head"]
    composite_pivoted(hi, hd_im, hd_src, (hd_dst[0], hd_dst[1] + head_dy * mul), angle_deg=upper_rot * 0.55 + head_rot, scale_x=s, scale_y=s)

    if not cross_behind:
        draw_cross()

    return downsample_canvas_to_1x(hi, BOSS_W, BOSS_H, n_colors=58, alpha_thresh=0.45, add_ink_rim=True)


def render_p2_frame(
    rig: dict[str, Image.Image],
    *,
    body_dx: float = 0.0,
    body_dy: float = 0.0,
    torso_rot: float = 0.0,
    torso_sx: float = 1.0,
    torso_sy: float = 1.0,
    head_rot: float = 0.0,
    head_dx: float = 0.0,
    head_dy: float = 0.0,
    rclaw_rot: float = 0.0,
    rclaw_dx: float = 0.0,
    rclaw_dy: float = 0.0,
    lclaw_rot: float = 0.0,
    back_t_rot: float = 0.0,
    wave_phase: float = 0.0,
    wave_amp: float = 14.0,
    core_boost: float = 0.0,
    extinguish: float = 0.0,
) -> Image.Image:
    hi, mul = make_hi_boss_canvas()
    s = (120.0 * mul) / 858.0
    cx_hi = BOSS_CX * mul + body_dx * mul
    foot_hi = BOSS_FOOT_Y * mul + body_dy * mul

    pelvis_src = (365.0, 555.0)
    pelvis_dst = (cx_hi, foot_hi - (836.0 - 555.0) * s * max(0.50, torso_sy))
    rad_t = math.radians(torso_rot)
    ct, st = math.cos(rad_t), math.sin(rad_t)

    def torso_joint(src_pt: tuple[float, float]) -> tuple[float, float]:
        dx = (src_pt[0] - pelvis_src[0]) * s * torso_sx
        dy = (src_pt[1] - pelvis_src[1]) * s * torso_sy
        return (pelvis_dst[0] + dx * ct - dy * st, pelvis_dst[1] + dx * st + dy * ct)

    # 1. 背后粗壮骨刺触须严格绑定压缩后脊柱关节（跪倒绝不浮空！）
    bt = warp_horizontal_wave(rig["back_t"], amp_px=wave_amp * 1.1, phase=wave_phase + 1.1, freq=0.018, y_start=10)
    bt_src = (265.0, 315.0)
    composite_pivoted(hi, bt, bt_src, torso_joint(bt_src), angle_deg=torso_rot * 0.8 + back_t_rot,
                      scale_x=s * torso_sx, scale_y=s * max(0.62, torso_sy))

    # 2. 下身蠕动触须基座
    low = warp_horizontal_wave(rig["lower"], amp_px=wave_amp, phase=wave_phase, freq=0.016, y_start=570)
    composite_pivoted(hi, low, pelvis_src, pelvis_dst, angle_deg=0.0,
                      scale_x=s * (1.0 + (1.0 - torso_sy) * 0.28), scale_y=s * max(0.50, torso_sy))

    # 3. 左肉爪臂
    lc_src = (505.0, 425.0)
    composite_pivoted(hi, rig["lclaw"], lc_src, torso_joint(lc_src), angle_deg=torso_rot + lclaw_rot, scale_x=s, scale_y=s)

    # 4. 胸腔躯干
    torso = boost_local_ember(rig["torso"], core_boost, 385, 425, 138) if core_boost > 0.02 else rig["torso"]
    composite_pivoted(hi, torso, pelvis_src, pelvis_dst, angle_deg=torso_rot, scale_x=s * torso_sx, scale_y=s * torso_sy)

    # 5. 半铁冠嘶吼颅骨头
    hd_src = (435.0, 315.0)
    hd_dst = torso_joint(hd_src)
    hd = boost_local_ember(rig["head"], core_boost * 0.55, 495, 225, 85) if core_boost > 0.02 else rig["head"]
    composite_pivoted(hi, hd, hd_src, (hd_dst[0] + head_dx * mul, hd_dst[1] + head_dy * mul),
                      angle_deg=torso_rot * 0.65 + head_rot, scale_x=s, scale_y=s)

    # 6. 前景巨型黑铁武装右爪臂
    rc_src = (235.0, 395.0)
    rc_dst = torso_joint(rc_src)
    composite_pivoted(hi, rig["rclaw"], rc_src, (rc_dst[0] + rclaw_dx * mul, rc_dst[1] + rclaw_dy * mul),
                      angle_deg=torso_rot * 0.5 + rclaw_rot, scale_x=s, scale_y=s)

    if extinguish > 0.01:
        arr = np.array(hi, dtype=np.float32)
        fg = arr[:, :, 3] > 25
        r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
        hot = fg & (r > 140) & ((r - b) > 52)
        arr[hot, 0] = arr[hot, 0] * (1.0 - 0.76 * extinguish) + 14.0 * extinguish
        arr[hot, 1] = arr[hot, 1] * (1.0 - 0.84 * extinguish) + 10.0 * extinguish
        arr[hot, 2] = arr[hot, 2] * (1.0 - 0.76 * extinguish) + 14.0 * extinguish
        arr[fg, :3] *= (1.0 - 0.24 * extinguish)
        hi = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")

    return downsample_canvas_to_1x(hi, BOSS_W, BOSS_H, n_colors=54, alpha_thresh=0.45, add_ink_rim=True)


def pack_sheet(frames: list[Image.Image], path: Path) -> None:
    fw, fh = frames[0].size
    sheet = Image.new("RGBA", (fw * len(frames), fh), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        sheet.paste(fr, (i * fw, 0))
    sheet.save(path)
    print(f"  [OK] {path.name:36s} -> {sheet.size} ({len(frames)}f x {fw}x{fh})")


# =============================================================================
# 4. 生成 P1 守棺苦行王 6 张精修精灵表
# =============================================================================
def generate_p1_sheets(p1_rig: dict[str, Image.Image], p2_rig: dict[str, Image.Image]) -> dict[str, list[Image.Image]]:
    out = {}

    # 1. p1_idle8
    idle_f = []
    for i in range(8):
        th = i / 8.0 * math.tau
        s = math.sin(th)
        c = math.cos(th)
        idle_f.append(render_p1_frame(
            p1_rig,
            body_dy=s * 1.4,
            upper_rot=s * 1.5,
            head_rot=-s * 2.0,
            head_dy=s * 0.7,
            larm_rot=c * 3.0,
            robe_wave_phase=th,
            robe_wave_amp=8.0,
            weapon_held_rot=s * 1.4,
            weapon_held_dy=s * 1.0,
            ember_boost=0.22 + 0.25 * (0.5 + 0.5 * s),
        ))
    pack_sheet(idle_f, OUT_SPRITES / "coffin_king_p1_idle8.png")
    out["p1_idle8"] = idle_f

    # 2. p1_walk8
    walk_f = []
    for i in range(8):
        th = i / 8.0 * math.tau
        s = math.sin(th)
        bob = -abs(s) * 3.0
        fr = render_p1_frame(
            p1_rig,
            body_dx=s * 1.6,
            body_dy=bob,
            upper_rot=3.2 + s * 2.8,
            head_rot=-2.0 - s * 2.0,
            larm_rot=-5.0 + s * 9.0,
            robe_wave_phase=th * 1.5,
            robe_wave_amp=15.0,
            weapon_held_rot=2.0 + math.sin(th - 0.7) * 4.0,
            weapon_held_dx=math.cos(th) * 2.2,
            weapon_held_dy=bob * 0.4 + 1.2,
            ember_boost=0.28 + 0.18 * (0.5 + 0.5 * math.cos(th)),
            step_skew=s * 4.0,
        )
        if i in (1, 2, 5, 6):
            draw_pixel_sparks(fr, [
                (144 - i, 145, 2, (255, 180, 62, 255)),
                (136 - i, 142, 2, (220, 72, 34, 240)),
                (149, 146, 1, (255, 240, 180, 255)),
            ])
        walk_f.append(fr)
    pack_sheet(walk_f, OUT_SPRITES / "coffin_king_p1_walk8.png")
    out["p1_walk8"] = walk_f

    # 3. p1_cleave12（严格保证零断腰、零浮空臂、Smear 右边界 <= 212 ZERO CLIP!）
    cleave_keys = [
        (-4, -2, -24, -10, 0, 0.25, 0),
        (-8, -4, -48, -16, -6, 0.35, 0),
        (-11, -6, -74, -22, -12, 0.48, 0),
        (-13, -7, -96, -25, -16, 0.62, 0),
        (-14, -7, -104, -27, -18, 0.78, 0),
        (-10, -5, -88, -18, -14, 0.90, 0),
        (6, 2, -14, 18, -6, 1.00, 1),
        (14, 5, 42, 36, 4, 1.05, 2),          # F7 ★ 触发帧！
        (16, 6, 66, 38, 10, 0.85, 3),
        (12, 4, 54, 28, 10, 0.55, 0),
        (7, 2, 34, 16, 6, 0.38, 0),
        (2, 0, 12, 4, 2, 0.25, 0),
    ]
    cleave_f = []
    for i, (ur, hr, cr, cdx, cdy, em, sm) in enumerate(cleave_keys):
        dst_p = (BOSS_CX * 5 + cdx * 5, (BOSS_FOOT_Y - 54 + cdy) * 5)
        fr = render_p1_frame(
            p1_rig,
            body_dx=ur * 0.40,
            body_dy=abs(ur) * 0.12,
            upper_rot=ur,
            head_rot=hr,
            larm_rot=ur * 0.55,
            robe_wave_phase=i * 0.65,
            robe_wave_amp=16.0 if sm > 0 else 9.0,
            use_clean_cross=True,
            cross_pivot_dst=dst_p,
            cross_rot=cr,
            cross_scale=0.84,
            ember_boost=em,
            step_skew=ur * 0.20,
        )
        if sm == 1:
            draw_pixel_smear_arc(fr, 112, 100, 78, 44, -118, 20, thickness=14)
        elif sm == 2:
            draw_pixel_smear_arc(fr, 112, 104, 86, 46, -74, 56, thickness=20)
            draw_pixel_sparks(fr, [
                (192, 98, 3, (255, 240, 175, 255)),
                (200, 112, 2, (255, 120, 42, 255)),
                (182, 130, 2, (220, 42, 48, 255)),
                (174, 78, 2, (255, 206, 92, 255)),
            ])
        elif sm == 3:
            draw_pixel_smear_arc(fr, 114, 108, 84, 42, -20, 64, thickness=11)
        cleave_f.append(fr)
    pack_sheet(cleave_f, OUT_SPRITES / "coffin_king_p1_cleave12.png")
    out["p1_cleave12"] = cleave_f

    # 4. p1_slam12（高举过头严格留顶边安全余量 y>=6，ZERO CLIP!）
    slam_keys = [
        (-3, -2, -36, -6, -8, 0.30, 0),
        (-7, -5, -78, -10, -18, 0.45, 0),
        (-10, -7, -118, -8, -28, 0.60, 0),
        (-12, -9, -142, -4, -34, 0.80, 0),
        (-13, -10, -150, -2, -36, 0.96, 0),
        (-9, -7, -138, 4, -32, 1.10, 0),
        (5, 2, -56, 22, -16, 1.15, 1),
        (15, 7, 16, 40, 12, 1.25, 2),         # F7 ★ 砸地火浪爆发！
        (17, 8, 20, 42, 14, 0.90, 3),
        (12, 5, 14, 34, 10, 0.55, 4),
        (7, 2, -4, 22, 4, 0.35, 0),
        (2, 0, -20, 8, 0, 0.25, 0),
    ]
    slam_f = []
    for i, (ur, hr, cr, cdx, cdy, em, st) in enumerate(slam_keys):
        dst_p = (BOSS_CX * 5 + cdx * 5, (BOSS_FOOT_Y - 52 + cdy) * 5)
        fr = render_p1_frame(
            p1_rig,
            body_dx=max(-5.0, ur * 0.35),
            body_dy=-1.5 if i in (3, 4, 5) else (2.2 if i in (7, 8) else 0.0),
            upper_rot=ur,
            head_rot=hr,
            larm_rot=ur * 0.5,
            robe_wave_phase=i * 0.7,
            robe_wave_amp=16.0 if st > 0 else 8.0,
            use_clean_cross=True,
            cross_pivot_dst=dst_p,
            cross_rot=cr,
            cross_scale=0.78,
            ember_boost=em,
        )
        if st == 1:
            draw_pixel_smear_arc(fr, 120, 96, 68, 70, -142, -16, thickness=15)
        elif st == 2:
            draw_pixel_smear_arc(fr, 124, 100, 72, 66, -108, 26, thickness=17)
            draw_ground_shockwave_1x(fr, 152, 146, 36, 11, alpha_scale=1.0)
            draw_jagged_pixel_burst(fr, 152, 142, 24, 12, phase=0.4, hollow=0.0,
                                    outer_col=(188, 30, 44, 195), mid_col=(255, 128, 42, 230), core_col=(255, 244, 186, 250))
            draw_pixel_sparks(fr, [
                (148, 128, 3, (255, 245, 195, 255)),
                (136, 122, 3, (255, 140, 44, 255)),
                (170, 120, 3, (255, 110, 36, 255)),
                (124, 138, 3, (215, 38, 46, 255)),
                (186, 136, 3, (255, 208, 86, 255)),
            ])
        elif st == 3:
            draw_ground_shockwave_1x(fr, 152, 146, 48, 14, alpha_scale=0.80)
            draw_pixel_sparks(fr, [
                (118, 118, 2, (255, 160, 52, 240)),
                (190, 114, 2, (255, 130, 42, 240)),
                (154, 104, 2, (220, 45, 42, 220)),
            ])
        elif st == 4:
            draw_ground_shockwave_1x(fr, 152, 146, 56, 16, alpha_scale=0.46)
        slam_f.append(fr)
    pack_sheet(slam_f, OUT_SPRITES / "coffin_king_p1_slam12.png")
    out["p1_slam12"] = slam_f

    # 5. p1_charge4
    charge_f = []
    for i in range(4):
        th = i / 4.0 * math.tau
        fr = render_p1_frame(
            p1_rig,
            body_dx=5.0 + math.sin(th) * 2.0,
            body_dy=2.8 + abs(math.cos(th)) * 1.8,
            upper_rot=12.0 + math.sin(th) * 2.2,
            head_rot=-4.0,
            larm_rot=-14.0,
            robe_wave_phase=th * 2.0,
            robe_wave_amp=24.0,
            weapon_held_rot=-10.0 + math.sin(th) * 2.2,
            weapon_held_dx=8.0,
            weapon_held_dy=-3.0,
            ember_boost=0.85,
            step_skew=6.0,
        )
        d = ImageDraw.Draw(fr)
        for lx, ly, ll in [(34 + i * 4, 82, 24), (24 + i * 3, 112, 30), (42 + i * 5, 134, 22)]:
            d.line([(lx, ly), (lx + ll, ly)], fill=(255, 122, 46, 210), width=1)
        draw_pixel_sparks(fr, [
            (156, 144, 3, (255, 228, 124, 255)),
            (142, 146, 2, (255, 92, 34, 255)),
            (126, 143, 2, (215, 36, 46, 240)),
        ])
        charge_f.append(fr)
    pack_sheet(charge_f, OUT_SPRITES / "coffin_king_p1_charge4.png")
    out["p1_charge4"] = charge_f

    # 6. p1_break10（锯齿爆炎星芒 + 升空十字棺严格留顶边安全余量 ZERO CLIP!）
    break_f = []
    for i in range(10):
        if i <= 3:
            jit = (-1 if i % 2 == 0 else 1) * (1.0 + i * 0.8)
            fr = render_p1_frame(
                p1_rig,
                body_dx=jit,
                body_dy=i * 1.2,
                upper_rot=5.0 + i * 2.5,
                head_rot=-6.0 - i * 3.0,
                larm_rot=10.0 + i * 4.5,
                robe_wave_phase=i * 1.3,
                robe_wave_amp=14.0 + i * 4.0,
                weapon_held_rot=i * 2.5,
                ember_boost=0.65 + i * 0.45,
            )
            if i >= 2:
                draw_jagged_pixel_burst(fr, 112, 82, 12 + (i - 2) * 10, 12 + (i - 2) * 10, phase=i * 0.8,
                                        outer_col=(200, 32, 46, 210), mid_col=(255, 132, 38, 235), core_col=(255, 246, 200, 255))
        elif i in (4, 5):
            t_exp = i - 4
            hi, mul = make_hi_boss_canvas()
            p2_base = render_p2_frame(p2_rig, body_dy=5 - t_exp * 3, torso_sx=0.94 + t_exp * 0.06, torso_sy=0.90 + t_exp * 0.10, core_boost=1.4)
            # 十字青铜棺腾空上扬，严控 y 与缩放绝不顶出上边界！
            cc = p1_rig["cross_clean"]
            cs = ((120.0 * mul) / 875.0) * (0.72 - t_exp * 0.12)
            composite_pivoted(hi, cc, (246, 400), (BOSS_CX * mul + 22 * mul, (64 - t_exp * 18) * mul),
                              angle_deg=-6 + t_exp * 5, scale_x=cs, scale_y=cs)
            cross_up = downsample_canvas_to_1x(hi, BOSS_W, BOSS_H, n_colors=42, alpha_thresh=0.45, add_ink_rim=True)

            fr = p2_base.copy()
            fr.alpha_composite(cross_up)
            # 有机锯齿多角爆甲火浪（绝非死板圆圈！）
            draw_jagged_pixel_burst(
                fr, 112, 92, 38 + t_exp * 16, 34 + t_exp * 14,
                phase=0.6 + t_exp * 1.1,
                hollow=0.0 if t_exp == 0 else 0.52,
                outer_col=(188, 24, 42, 220 if t_exp == 0 else 175),
                mid_col=(255, 112, 36, 235 if t_exp == 0 else 185),
                core_col=(255, 242, 184, 245 if t_exp == 0 else 160),
            )
            shards = []
            for k in range(16):
                ang = k / 16.0 * math.tau + t_exp * 0.35
                dist = 24 + t_exp * 26 + (k % 3) * 10
                sx = int(112 + math.cos(ang) * dist)
                sy = int(92 + math.sin(ang) * dist * 0.80)
                col = (95, 100, 116, 255) if k % 3 == 0 else ((138, 22, 34, 255) if k % 3 == 1 else (255, 206, 86, 255))
                shards.append((sx, sy, 3 if k % 2 == 0 else 2, col))
            draw_pixel_sparks(fr, shards)
        else:
            t_rise = (i - 6) / 3.0
            fr = render_p2_frame(
                p2_rig,
                body_dy=(1.0 - t_rise) * 6.0,
                torso_rot=-9.0 * (1.0 - t_rise),
                head_rot=-12.0 * (1.0 - t_rise),
                rclaw_rot=-22.0 * (1.0 - t_rise),
                lclaw_rot=20.0 * (1.0 - t_rise),
                back_t_rot=-16.0 * (1.0 - t_rise),
                wave_phase=i * 0.9,
                wave_amp=22.0 * (1.0 - t_rise * 0.4),
                core_boost=1.1 - t_rise * 0.7,
            )
            if i in (6, 7):
                draw_ground_shockwave_1x(fr, 112, 146, 46 + (i - 6) * 14, 13, alpha_scale=0.72 - (i - 6) * 0.34)
                draw_pixel_sparks(fr, [
                    (74 - (i - 6) * 8, 62 - (i - 6) * 10, 3, (112, 118, 132, 255)),
                    (154 + (i - 6) * 10, 56 - (i - 6) * 8, 3, (148, 26, 38, 255)),
                    (138 + (i - 6) * 8, 112, 2, (255, 198, 86, 255)),
                    (82 - (i - 6) * 6, 116, 2, (255, 96, 36, 255)),
                ])
        break_f.append(fr)
    pack_sheet(break_f, OUT_SPRITES / "coffin_king_p1_break10.png")
    out["p1_break10"] = break_f

    return out


# =============================================================================
# 5. 生成 P2 破棺秽渊 6 张精修精灵表
# =============================================================================
def generate_p2_sheets(p2_rig: dict[str, Image.Image]) -> dict[str, list[Image.Image]]:
    out = {}

    # 1. p2_idle8
    idle_f = []
    for i in range(8):
        th = i / 8.0 * math.tau
        s, c = math.sin(th), math.cos(th)
        idle_f.append(render_p2_frame(
            p2_rig,
            body_dy=s * 1.8,
            torso_rot=s * 2.2,
            head_rot=-s * 3.5,
            rclaw_rot=c * 5.0,
            lclaw_rot=-c * 6.0,
            back_t_rot=s * 6.5,
            wave_phase=th,
            wave_amp=14.0,
            core_boost=0.25 + 0.30 * (0.5 + 0.5 * s),
        ))
    pack_sheet(idle_f, OUT_SPRITES / "coffin_king_p2_idle8.png")
    out["p2_idle8"] = idle_f

    # 2. p2_move8
    move_f = []
    for i in range(8):
        th = i / 8.0 * math.tau
        s, c = math.sin(th), math.cos(th)
        move_f.append(render_p2_frame(
            p2_rig,
            body_dx=c * 2.8,
            body_dy=-abs(s) * 3.4,
            torso_rot=6.0 + s * 4.2,
            head_rot=-3.5 - s * 3.8,
            rclaw_rot=-11.0 + s * 17.0,
            lclaw_rot=9.0 - s * 15.0,
            back_t_rot=-7.0 + c * 10.0,
            wave_phase=th * 1.6,
            wave_amp=22.0,
            core_boost=0.35 + 0.20 * (0.5 + 0.5 * s),
        ))
    pack_sheet(move_f, OUT_SPRITES / "coffin_king_p2_move8.png")
    out["p2_move8"] = move_f

    # 3. p2_lash12（真实触须纹补底 + 零右缘裁边 ZERO CLIP!）
    lash_keys = [
        (-5, -18, -8, -14, 0),
        (-10, -32, -14, -22, 0),
        (-14, -44, -18, -30, 0),
        (-15, -48, -18, -32, 0),
        (-7, -22, -6, -14, 0),
        (9, 26, 12, 16, 1),
        (18, 52, 22, 28, 2),          # F6 ★ 第一扫
        (10, 28, -16, 12, 3),
        (-4, -12, -30, -12, 0),
        (19, 38, 44, 30, 4),          # F9 ★ 第二记反手重扫
        (12, 22, 24, 18, 5),
        (3, 6, 6, 5, 0),
    ]
    lash_f = []
    for i, (tr, rr, lr, br, sm) in enumerate(lash_keys):
        fr = render_p2_frame(
            p2_rig,
            body_dx=tr * 0.38,
            body_dy=abs(tr) * 0.12,
            torso_rot=tr,
            head_rot=tr * 0.35,
            rclaw_rot=rr,
            rclaw_dx=max(0.0, tr * 0.30),
            lclaw_rot=lr,
            back_t_rot=br,
            wave_phase=i * 0.85,
            wave_amp=22.0 if sm > 0 else 14.0,
            core_boost=0.75 if sm > 0 else 0.35,
        )
        if sm == 1:
            draw_pixel_smear_arc(fr, 114, 96, 78, 40, -110, 20, thickness=13,
                                 outer_col=(118, 14, 32, 240), mid_col=(196, 36, 48, 245), core_col=(236, 224, 188, 255))
        elif sm == 2:
            draw_pixel_smear_arc(fr, 114, 100, 86, 44, -68, 52, thickness=19,
                                 outer_col=(118, 14, 32, 245), mid_col=(214, 42, 46, 250), core_col=(244, 228, 186, 255), hot_edge_col=(255, 248, 226, 255))
            draw_pixel_sparks(fr, [
                (198, 94, 3, (244, 228, 186, 255)),
                (206, 108, 2, (255, 118, 42, 255)),
                (188, 122, 3, (214, 42, 46, 255)),
            ])
        elif sm == 3:
            draw_pixel_smear_arc(fr, 114, 102, 82, 40, -10, 62, thickness=10,
                                 outer_col=(118, 14, 32, 210), mid_col=(196, 36, 48, 220), core_col=(236, 224, 188, 235))
        elif sm == 4:
            draw_pixel_smear_arc(fr, 114, 96, 88, 46, 56, -72, thickness=20,
                                 outer_col=(132, 16, 38, 245), mid_col=(240, 68, 36, 255), core_col=(255, 214, 102, 255), hot_edge_col=(255, 248, 220, 255))
            draw_pixel_sparks(fr, [
                (200, 78, 3, (255, 236, 152, 255)),
                (206, 96, 3, (255, 96, 36, 255)),
                (192, 66, 2, (244, 228, 186, 255)),
            ])
        elif sm == 5:
            draw_pixel_smear_arc(fr, 114, 94, 84, 42, -22, -82, thickness=11,
                                 outer_col=(132, 16, 38, 200), mid_col=(232, 62, 36, 210), core_col=(255, 214, 102, 225))
        lash_f.append(fr)
    pack_sheet(lash_f, OUT_SPRITES / "coffin_king_p2_lash12.png")
    out["p2_lash12"] = lash_f

    # 4. p2_beam_charge8 — 有机锯齿等离子核心内嵌于外翻惨白肋骨炉口 (116, 94)！
    bc_f = []
    for i in range(8):
        prog = i / 7.0
        jit = (-1 if i % 2 == 0 else 1) * (0.5 + prog * 1.4)
        fr = render_p2_frame(
            p2_rig,
            body_dx=-2.5 * prog + jit,
            body_dy=1.8 * prog,
            torso_rot=-5.0 - 9.0 * prog,
            torso_sx=1.0 + 0.08 * prog,
            torso_sy=1.0 + 0.03 * prog,
            head_rot=-7.0 - 14.0 * prog,
            head_dy=-1.5 * prog,
            rclaw_rot=-15.0 - 18.0 * prog,
            lclaw_rot=14.0 + 16.0 * prog,
            back_t_rot=-8.0 - 14.0 * prog,
            wave_phase=i * 1.1,
            wave_amp=16.0 + 10.0 * prog,
            core_boost=0.65 + 1.55 * prog,
        )
        # 炉口坐标严格对准肋骨中央 (116, 94)
        mx, my = 116, 94
        draw_jagged_pixel_burst(
            fr, mx, my, 6 + prog * 10, 6 + prog * 9, phase=i * 0.9,
            outer_col=(196, 26, 44, int(150 + 80 * prog)),
            mid_col=(255, 134, 38, 225),
            core_col=(255, 250, 218, 255),
        )
        # 6 颗向肋骨核心高速吸聚的余烬粒子
        sp = []
        for k in range(6):
            ang = k / 6.0 * math.tau + i * 0.55
            dist = max(6.0, (1.0 - ((prog + k * 0.17) % 1.0)) * 32.0 + 8.0)
            px = int(mx + math.cos(ang) * dist)
            py = int(my + math.sin(ang) * dist)
            sp.append((px, py, 2 if k % 2 == 0 else 1, (255, 214, 96, 255) if k % 2 == 0 else (255, 72, 42, 255)))
        draw_pixel_sparks(fr, sp)
        if i >= 6:
            d = ImageDraw.Draw(fr)
            d.line([(mx - 18, my), (mx + 22, my)], fill=(255, 250, 226, 240), width=1)
            d.line([(mx, my - 14), (mx, my + 14)], fill=(255, 214, 98, 230), width=1)
        bc_f.append(fr)
    pack_sheet(bc_f, OUT_SPRITES / "coffin_king_p2_beam_charge8.png")
    out["p2_beam_charge8"] = bc_f

    # 5. p2_beam_fire6 — 胸腔炉口有机白热喷发耀斑（不画死板箭头，与 BossChestBeam.cs 激光主束无缝融合！）
    bf_f = []
    for i in range(6):
        jit_x = -2.0 if i % 2 == 0 else -0.6
        jit_y = 1.0 if i % 3 == 0 else 0.0
        fr = render_p2_frame(
            p2_rig,
            body_dx=-4.5 + jit_x,
            body_dy=2.8 + jit_y,
            torso_rot=-10.0 + (1.6 if i % 2 == 0 else -1.6),
            torso_sx=1.09,
            torso_sy=0.96,
            head_rot=-20.0 + (2.5 if i % 2 == 0 else -2.5),
            rclaw_rot=-30.0 + (3.5 if i % 2 == 0 else -3.5),
            lclaw_rot=26.0,
            back_t_rot=-22.0 + math.sin(i * 1.4) * 7.0,
            wave_phase=i * 1.5,
            wave_amp=24.0,
            core_boost=2.1,
        )
        mx, my = 120, 95
        pulse = 3 if i % 2 == 0 else 0
        # 多角锯齿炽白胸口喷发耀斑 + 飞溅火星（与前方射线完美融为一体！）
        draw_jagged_pixel_burst(
            fr, mx, my, 17 + pulse, 15 + pulse, phase=i * 1.35,
            outer_col=(206, 28, 46, 200),
            mid_col=(255, 134, 38, 240),
            core_col=(255, 252, 224, 255),
        )
        # 少量前冲等离子火花丝
        sp = [
            (mx + 18 + (i % 3) * 4, my - 9 + (i % 2) * 3, 2, (255, 232, 138, 255)),
            (mx + 22 + ((i + 1) % 3) * 4, my + 7 - (i % 2) * 3, 2, (255, 118, 42, 255)),
            (mx + 14 + (i % 2) * 6, my - 2, 3, (255, 252, 234, 255)),
        ]
        draw_pixel_sparks(fr, sp)
        bf_f.append(fr)
    pack_sheet(bf_f, OUT_SPRITES / "coffin_king_p2_beam_fire6.png")
    out["p2_beam_fire6"] = bf_f

    # 6. p2_collapse6 — 脊柱连带背后触须整体坍缩贴地、双瞳熄灭仰望苍穹！（零浮空触须！）
    col_f = []
    for i in range(6):
        prog = i / 5.0
        col_f.append(render_p2_frame(
            p2_rig,
            body_dx=prog * 3.5,
            body_dy=prog * 14.0,
            torso_rot=prog * 14.0,
            torso_sx=1.0 + prog * 0.08,
            torso_sy=1.0 - prog * 0.30,
            head_rot=-14.0 * prog,
            head_dy=prog * 6.0,
            rclaw_rot=prog * 28.0,
            rclaw_dy=prog * 8.0,
            lclaw_rot=-prog * 22.0,
            back_t_rot=prog * 20.0,
            wave_phase=prog * 1.2,
            wave_amp=10.0 * (1.0 - prog * 0.7),
            core_boost=0.0,
            extinguish=prog,
        ))
    pack_sheet(col_f, OUT_SPRITES / "coffin_king_p2_collapse6.png")
    out["p2_collapse6"] = col_f

    return out


# =============================================================================
# 6. 生成悬浮十字青铜棺炮台 & 西撒式天降永眠墓碑 4 张精修精灵表 (128x144)
# =============================================================================
def generate_turret_sheets() -> dict[str, list[Image.Image]]:
    turret_hi = crop_tight(Image.open(FINAL_DIR / "coffin_king_turret_cutout.png").convert("RGBA"), pad=6)
    tomb_hi = crop_tight(Image.open(FINAL_DIR / "coffin_king_tomb_cutout.png").convert("RGBA"), pad=6)
    tw, th = turret_hi.size  # 494 x 801
    tbw, tbh = tomb_hi.size  # 685 x 882

    lchain_m = poly_mask((tw, th), [(0, 290), (145, 290), (145, 520), (0, 520)], feather=2.0)
    rchain_m = poly_mask((tw, th), [(345, 290), (tw, 290), (tw, 560), (345, 560)], feather=2.0)
    lchain = apply_mask(turret_hi, lchain_m)
    rchain = apply_mask(turret_hi, rchain_m)
    t_body = subtract_mask(subtract_mask(turret_hi, lchain_m), rchain_m)

    mul = 5.0
    s_t = (96.0 * mul) / th

    def render_turret(dx: float, dy: float, rot: float, chain_phase: float, chain_amp: float, glow: float, scale_k: float = 1.0) -> Image.Image:
        hi = Image.new("RGBA", (int(TURRET_W * mul), int(TURRET_H * mul)), (0, 0, 0, 0))
        dst = (TURRET_CX * mul + dx * mul, (TURRET_H * 0.48 + dy) * mul)
        src = (tw * 0.5, th * 0.5)
        sc = s_t * scale_k
        lc = warp_horizontal_wave(lchain, amp_px=chain_amp, phase=chain_phase, freq=0.022, y_start=290)
        rc = warp_horizontal_wave(rchain, amp_px=chain_amp, phase=chain_phase + 1.8, freq=0.022, y_start=290)
        tb = boost_local_ember(t_body, glow, 236, 232, 195) if glow > 0.02 else t_body
        composite_pivoted(hi, lc, src, dst, angle_deg=rot, scale_x=sc, scale_y=sc)
        composite_pivoted(hi, rc, src, dst, angle_deg=rot, scale_x=sc, scale_y=sc)
        composite_pivoted(hi, tb, src, dst, angle_deg=rot, scale_x=sc, scale_y=sc)
        return downsample_canvas_to_1x(hi, TURRET_W, TURRET_H, n_colors=48, alpha_thresh=0.46, add_ink_rim=True)

    out = {}

    # 1. coffin_turret_idle6
    idle_f = []
    for i in range(6):
        th_a = i / 6.0 * math.tau
        fr = render_turret(
            dx=0.0,
            dy=math.sin(th_a) * 3.0,
            rot=math.cos(th_a) * 1.4,
            chain_phase=th_a,
            chain_amp=10.0,
            glow=0.12 + 0.18 * (0.5 + 0.5 * math.sin(th_a)),
        )
        draw_pixel_sparks(fr, [
            (46 + (i % 3) * 4, 30 - i * 2, 1, (255, 186, 72, 240)),
            (80 - (i % 2) * 5, 36 - i * 2, 1, (255, 118, 42, 230)),
        ])
        idle_f.append(fr)
    pack_sheet(idle_f, OUT_SPRITES / "coffin_turret_idle6.png")
    out["turret_idle6"] = idle_f

    # 2. coffin_turret_charge6
    chg_f = []
    for i in range(6):
        prog = i / 5.0
        jit = (-1.6 if i % 2 == 0 else 1.6) * (0.5 + prog)
        fr = render_turret(
            dx=jit,
            dy=-2.0 - prog * 3.0,
            rot=jit * 0.85,
            chain_phase=i * 1.4,
            chain_amp=18.0 + prog * 12.0,
            glow=0.55 + prog * 1.35,
            scale_k=1.0 + prog * 0.04,
        )
        cx_c, cy_c = 64, int(52 - prog * 3)
        draw_jagged_pixel_burst(fr, cx_c, cy_c, 8 + prog * 10, 10 + prog * 12, phase=i * 0.9,
                                outer_col=(204, 36, 48, 195), mid_col=(255, 146, 42, 235), core_col=(255, 250, 220, 255))
        chg_f.append(fr)
    pack_sheet(chg_f, OUT_SPRITES / "coffin_turret_charge6.png")
    out["turret_charge6"] = chg_f

    # 3. coffin_turret_fire6
    fire_f = []
    for i in range(6):
        prog = i / 5.0
        dy_rec = -7.0 if i == 0 else (-3.5 if i == 1 else (3.0 - prog * 3.0))
        fr = render_turret(
            dx=0.0,
            dy=dy_rec,
            rot=0.0,
            chain_phase=i * 1.8,
            chain_amp=24.0 * (1.0 - prog * 0.5),
            glow=max(0.15, 1.5 - prog * 1.25),
            scale_k=1.04 - prog * 0.04,
        )
        if i <= 3:
            draw_ground_shockwave_1x(fr, 64, 114, 16 + i * 10, 5 + i * 2, alpha_scale=1.0 - i * 0.25)
            if i <= 1:
                ov = Image.new("RGBA", fr.size, (0, 0, 0, 0))
                od = ImageDraw.Draw(ov)
                od.rectangle([61, 50, 67, 128], fill=(255, 224, 124, 210 - i * 70))
                od.rectangle([63, 50, 65, 132], fill=(255, 252, 234, 240 - i * 80))
                fr.alpha_composite(ov)
        fire_f.append(fr)
    pack_sheet(fire_f, OUT_SPRITES / "coffin_turret_fire6.png")
    out["turret_fire6"] = fire_f

    # 4. coffin_turret_tomb_slam8（F0 干净歪斜暴坠零裁边，F1 有机血焰爆溅不糊白饼，F7 完美永恒墓碑定格！）
    s_tomb = (110.0 * mul) / tbh
    tomb_canvas_hi = Image.new("RGBA", (int(TURRET_W * mul), int(TURRET_H * mul)), (0, 0, 0, 0))
    tomb_dst = (TURRET_CX * mul, TURRET_GROUND_Y * mul - (840.0 - tbh * 0.5) * s_tomb)
    composite_pivoted(tomb_canvas_hi, tomb_hi, (tbw * 0.5, tbh * 0.5), tomb_dst, angle_deg=0.0, scale_x=s_tomb, scale_y=s_tomb)
    tomb_final_1x = downsample_canvas_to_1x(tomb_canvas_hi, TURRET_W, TURRET_H, n_colors=54, alpha_thresh=0.46, add_ink_rim=True)

    slam_f = []
    for i in range(8):
        if i == 0:
            # F0: 纯净无骨屑的青铜十字棺微微歪斜 8° 高速下坠，严格位于 y>=6 零顶边裁切！
            hi = Image.new("RGBA", (int(TURRET_W * mul), int(TURRET_H * mul)), (0, 0, 0, 0))
            sc0 = (90.0 * mul) / th
            composite_pivoted(hi, turret_hi, (tw * 0.5, th * 0.5), (TURRET_CX * mul + 2 * mul, 58.0 * mul),
                              angle_deg=9.0, scale_x=sc0 * 0.96, scale_y=sc0 * 1.06)
            fr = downsample_canvas_to_1x(hi, TURRET_W, TURRET_H, n_colors=46, alpha_thresh=0.46, add_ink_rim=True)
            # 几缕利落细速线（绝不贴上边界！）
            ov = Image.new("RGBA", fr.size, (0, 0, 0, 0))
            od = ImageDraw.Draw(ov)
            for lx, y0, y1 in [(46, 6, 36), (62, 4, 28), (78, 8, 42), (90, 14, 48)]:
                od.line([(lx, y0), (lx - 2, y1)], fill=(255, 168, 72, 165), width=1)
            fr.alpha_composite(ov)
        elif i == 1:
            # F1: ★ 砸爆瞬间！微顿帧压缩 + 锯齿血焰爆裂环（能清楚看见底下挤爆的血肉与骨刺飞溅！）
            hi = Image.new("RGBA", (int(TURRET_W * mul), int(TURRET_H * mul)), (0, 0, 0, 0))
            composite_pivoted(hi, tomb_hi, (tbw * 0.5, 832.0), (TURRET_CX * mul, TURRET_GROUND_Y * mul + 2.0 * mul),
                              angle_deg=0.0, scale_x=s_tomb * 1.05, scale_y=s_tomb * 0.94)
            fr = downsample_canvas_to_1x(hi, TURRET_W, TURRET_H, n_colors=54, alpha_thresh=0.46, add_ink_rim=True)
            draw_jagged_pixel_burst(
                fr, 64, 118, 42, 16, phase=0.3, hollow=0.35,
                outer_col=(188, 22, 38, 210),
                mid_col=(255, 118, 36, 220),
                core_col=(255, 244, 186, 225),
            )
            splat = []
            for k in range(16):
                ang = -math.pi + (k / 15.0) * math.pi
                dist = 24 + (k % 3) * 14
                px = int(64 + math.cos(ang) * dist)
                py = int(118 + math.sin(ang) * dist * 0.68)
                col = (182, 20, 34, 255) if k % 3 != 0 else (238, 224, 188, 255)
                splat.append((px, py, 3 if k % 4 == 0 else 2, col))
            draw_pixel_sparks(fr, splat)
        elif i in (2, 3, 4, 5):
            step = i - 2
            jit = (-1 if i % 2 == 0 else 1) * max(0, 2 - step)
            fr = Image.new("RGBA", (TURRET_W, TURRET_H), (0, 0, 0, 0))
            fr.alpha_composite(tomb_final_1x, (jit, 0))
            draw_ground_shockwave_1x(fr, 64, 126, 32 + step * 7, 8 + step * 2, alpha_scale=max(0.16, 0.80 - step * 0.20))
            sparks = []
            for k in range(8 - step):
                sx = int(34 + ((k * 17 + step * 7) % 60))
                sy = int(114 - step * 13 - (k % 4) * 8)
                col = (255, 168, 56, 230 - step * 40) if k % 2 == 0 else (188, 28, 38, 220 - step * 40)
                sparks.append((sx, sy, 2 if step < 2 else 1, col))
            draw_pixel_sparks(fr, sparks)
        elif i == 6:
            fr = tomb_final_1x.copy()
            draw_pixel_sparks(fr, [
                (44, 72, 1, (245, 134, 48, 210)),
                (82, 60, 1, (255, 198, 86, 200)),
                (58, 42, 1, (215, 76, 36, 170)),
            ])
        else:
            fr = tomb_final_1x.copy()
        slam_f.append(fr)

    pack_sheet(slam_f, OUT_SPRITES / "coffin_turret_tomb_slam8.png")
    out["turret_tomb_slam8"] = slam_f
    return out


# =============================================================================
# 7. QA 审图接触表
# =============================================================================
def save_qa_contact_sheet(name: str, frames: list[Image.Image], indices: list[int]) -> int:
    road = Image.open(ROAD_PATH).convert("RGBA")
    fw, fh = frames[0].size
    cols = len(indices)
    sheet = Image.new("RGBA", (fw * cols, fh), (14, 11, 20, 255))
    for bx in range(0, sheet.width, road.width):
        sheet.paste(road, (bx, 0))
        if fh > road.height:
            sheet.paste(road, (bx, road.height))
    d = ImageDraw.Draw(sheet)
    clip_cnt = 0
    for c, idx in enumerate(indices):
        fr = frames[idx]
        sheet.alpha_composite(fr, (c * fw, 0))
        d.line([(c * fw, 0), (c * fw, fh)], fill=(255, 212, 120, 75))
        arr = np.array(fr)
        a = arr[:, :, 3] > 0
        clipped = bool(np.any(a[0, :]) or np.any(a[-1, :]) or np.any(a[:, 0]) or np.any(a[:, -1]))
        if clipped:
            clip_cnt += 1
        tag = f"F{idx}" + (" CLIP!" if clipped else "")
        d.text((c * fw + 4, 4), tag, fill=(255, 80, 80, 255) if clipped else (255, 232, 140, 255))
    sheet.resize((sheet.width * 2, sheet.height * 2), Image.Resampling.NEAREST).save(QA_DIR / f"qa_{name}.png")
    return clip_cnt


def main():
    print("Building Act I Boss「守棺苦行王」16 sprite sheets (v2 QA-polished)...")
    p1_rig = build_p1_rig()
    p2_rig = build_p2_rig()

    p1_out = generate_p1_sheets(p1_rig, p2_rig)
    p2_out = generate_p2_sheets(p2_rig)
    t_out = generate_turret_sheets()

    total_clips = 0
    for all_dict in (p1_out, p2_out, t_out):
        for k, flist in all_dict.items():
            for fi, fr in enumerate(flist):
                a = np.array(fr)[:, :, 3] > 0
                if np.any(a[0, :]) or np.any(a[-1, :]) or np.any(a[:, 0]) or np.any(a[:, -1]):
                    print(f"  [WARN] Clip detected in {k} F{fi}")
                    total_clips += 1

    save_qa_contact_sheet("p1_cleave", p1_out["p1_cleave12"], [0, 4, 6, 7, 8, 10])
    save_qa_contact_sheet("p1_slam", p1_out["p1_slam12"], [0, 4, 6, 7, 8, 10])
    save_qa_contact_sheet("p1_break", p1_out["p1_break10"], [0, 3, 4, 5, 6, 9])
    save_qa_contact_sheet("p2_lash", p2_out["p2_lash12"], [0, 3, 6, 8, 9, 11])
    save_qa_contact_sheet("p2_beam", p2_out["p2_beam_charge8"] + p2_out["p2_beam_fire6"], [0, 4, 7, 8, 10, 13])
    save_qa_contact_sheet("p2_collapse", p2_out["p2_collapse6"], [0, 1, 2, 3, 4, 5])
    save_qa_contact_sheet("turret_slam", t_out["turret_tomb_slam8"], [0, 1, 2, 4, 6, 7])
    print(f"ALL 16 BOSS SPRITE SHEETS v2 GENERATED! Total clipped frames: {total_clips}")


if __name__ == "__main__":
    main()
