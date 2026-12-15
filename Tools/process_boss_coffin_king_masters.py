"""
EmberDown Act I 关底首领「守棺苦行王」Nano Banana 3 高精母版 → 真 32-bit 像素精修管线 & 实机玄武岩试拍展板
功能：
  1. 归档 Nano Banana 3 生成的三张 1024x1024 厚涂母版至 Tools/raw_cache/boss_coffin_king_masters/
  2. 精准去除纯平深石板背景 (#1b1d29)（边缘 BFS 漫水 + 内部闭合孔洞检测 + 边缘蓝灰去溢色）
  3. 真正 32-bit 像素降采样与 48 色厚涂色板量化（无抖动、硬 Alpha 轮廓、保留炽金/薪王炭火高亮像素、1px 暗墨修边）
  4. 直接用真实 P2 残骸（熄灭金瞳 + 压扁坍缩）与真实 #3 悬浮青铜十字棺合成实机版「西撒同款天降墓碑」预览
  5. 渲染 2x 实机 Style B1 玄武岩地板同框比例对比展板 + 3x 像素簇近景审图板
"""

from __future__ import annotations

import shutil
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
BRAIN_DIR = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\d8f6c191-88f5-47b1-a117-b36ffb51027e")
ARTIFACT_MEDIA = BRAIN_DIR / "bestiary_media"
MASTERS_DIR = ROOT / "Tools" / "raw_cache" / "boss_coffin_king_masters"
OUT_CACHE = ROOT / "Tools" / "raw_cache" / "boss_coffin_king_concept"

MASTERS_DIR.mkdir(parents=True, exist_ok=True)
OUT_CACHE.mkdir(parents=True, exist_ok=True)
ARTIFACT_MEDIA.mkdir(parents=True, exist_ok=True)

ROAD_PATH = ROOT / "Assets" / "Sprites" / "Environment" / "Cemetery" / "road_25d_tile.png"
ASH_PATH = ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle8.png"
BELL_PATH = ROOT / "Assets" / "Sprites" / "Enemies" / "bell_penitent_idle8.png"
REAPER_PATH = ROOT / "Assets" / "Sprites" / "Enemies" / "reaper_skel_idle8.png"

SRC_FILES = {
    "p1": BRAIN_DIR / "coffin_king_phase1_armored_1797345764143.jpg",
    "p2": BRAIN_DIR / "coffin_king_phase2_abyssal_horror_1797345706902.jpg",
    "turret": BRAIN_DIR / "floating_bronze_coffin_crucifix_turret_1797345825498.jpg",
}


def extract_from_flat_slate(im_rgb: Image.Image) -> Image.Image:
    """从纯平 #1b1d29 深青灰石板背景精准抠出角色（含内部闭合空洞），并去除抗锯齿蓝灰边缘。"""
    arr = np.array(im_rgb.convert("RGB"), dtype=np.float32)
    h, w, _ = arr.shape

    # 取四角 24x24 像素中位数作为精确背景色
    corners = np.concatenate([
        arr[:24, :24].reshape(-1, 3),
        arr[:24, -24:].reshape(-1, 3),
        arr[-24:, :24].reshape(-1, 3),
        arr[-24:, -24:].reshape(-1, 3),
    ], axis=0)
    bg_rgb = np.median(corners, axis=0)

    dist = np.linalg.norm(arr - bg_rgb[None, None, :], axis=2)

    # 1. 外部边缘 4 邻域 BFS 漫水，精准吃掉所有外部纯平背景（阈值 18 足够覆盖 JPEG 轻微压缩抖动）
    bg_candidate = dist <= 18.0
    bg_mask = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if bg_candidate[0, x] and not bg_mask[0, x]:
            bg_mask[0, x] = True
            q.append((0, x))
        if bg_candidate[h - 1, x] and not bg_mask[h - 1, x]:
            bg_mask[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if bg_candidate[y, 0] and not bg_mask[y, 0]:
            bg_mask[y, 0] = True
            q.append((y, 0))
        if bg_candidate[y, w - 1] and not bg_mask[y, w - 1]:
            bg_mask[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        if cy > 0 and bg_candidate[cy - 1, cx] and not bg_mask[cy - 1, cx]:
            bg_mask[cy - 1, cx] = True
            q.append((cy - 1, cx))
        if cy + 1 < h and bg_candidate[cy + 1, cx] and not bg_mask[cy + 1, cx]:
            bg_mask[cy + 1, cx] = True
            q.append((cy + 1, cx))
        if cx > 0 and bg_candidate[cy, cx - 1] and not bg_mask[cy, cx - 1]:
            bg_mask[cy, cx - 1] = True
            q.append((cy, cx - 1))
        if cx + 1 < w and bg_candidate[cy, cx + 1] and not bg_mask[cy, cx + 1]:
            bg_mask[cy, cx + 1] = True
            q.append((cy, cx + 1))

    # 2. 识别内部闭合背景孔洞（双腿之间、锁链环洞、触手缝隙）：
    #    满足与背景极度接近 (dist <= 9.5) 且明显偏蓝灰 (B - R >= 8.5)，且连通块 >= 24 像素
    blue_bias = arr[:, :, 2] - arr[:, :, 0]
    inner_cand = (~bg_mask) & (dist <= 9.5) & (blue_bias >= 8.5)
    visited = np.zeros((h, w), dtype=bool)
    ys, xs = np.where(inner_cand)
    for sy, sx in zip(ys, xs):
        if visited[sy, sx]:
            continue
        comp = []
        dq = deque([(int(sy), int(sx))])
        visited[sy, sx] = True
        while dq:
            cy, cx = dq.popleft()
            comp.append((cy, cx))
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < h and 0 <= nx < w and inner_cand[ny, nx] and not visited[ny, nx]:
                    visited[ny, nx] = True
                    dq.append((ny, nx))
        if len(comp) >= 20:
            for cy, cx in comp:
                bg_mask[cy, cx] = True

    # 3. 对紧贴 bg_mask 的 1~2px 过渡抗锯齿柔边：若偏背景色则剥离，防止降采样出蓝灰毛边
    alpha = np.where(bg_mask, 0.0, 255.0).astype(np.float32)
    for _ in range(2):
        # 找紧邻透明区的边缘像素
        pad = np.pad(alpha == 0, 1, mode="constant", constant_values=True)
        near_bg = pad[:-2, 1:-1] | pad[2:, 1:-1] | pad[1:-1, :-2] | pad[1:-1, 2:]
        fringe = (alpha > 0) & near_bg & (dist < 28.0) & (blue_bias > 5.0)
        alpha[fringe] = 0.0

    # 对极少孤立噪点（< 6px）清理
    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[:, :, :3] = np.clip(arr, 0, 255).astype(np.uint8)
    out[:, :, 3] = alpha.astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def crop_tight(im: Image.Image, pad: int = 8) -> Image.Image:
    bbox = im.getbbox()
    if bbox is None:
        return im
    x0, y0, x1, y1 = bbox
    x0 = max(0, x0 - pad)
    y0 = max(0, y0 - pad)
    x1 = min(im.width, x1 + pad)
    y1 = min(im.height, y1 + pad)
    return im.crop((x0, y0, x1, y1))


def boost_ember_and_patina_for_downsample(rgb_np: np.ndarray, a_np: np.ndarray) -> np.ndarray:
    """
    在 1024 -> 124 降采样前对极细的「薪王柴薪火纹 / 炽金血瞳 / 青铜绿锈」做局部保真微提振，
    避免 1~2px 细火裂纹被大面积黑铁 LANCZOS 均值吃暗，同时保持整体沉郁厚涂基调绝不发霓虹。
    """
    out = rgb_np.copy()
    fg = a_np > 0.5
    r, g, b = out[:, :, 0], out[:, :, 1], out[:, :, 2]

    # 1. 仅针对真正炽热的橙金火光像素（排除惨白骨刺 b>82 与暗红凝血肉 g<50）
    ember = fg & (r > 158) & (g > 52) & (g < r * 0.78) & (b < 78) & ((r - b) > 95)
    if np.any(ember):
        out[ember, 0] = np.clip(out[ember, 0] * 1.18 + 12.0, 0, 255)
        out[ember, 1] = np.clip(out[ember, 1] * 1.12 + 4.0, 0, 255)
        out[ember, 2] = np.clip(out[ember, 2] * 0.85, 0, 255)

    # 2. 青铜氧化铜绿（G >= R 且 B 适中，避免铜绿在暗缩后变成单调泥褐）
    patina = fg & (g > r + 4) & (g > 55) & (b > 48)
    if np.any(patina):
        out[patina, 0] = np.clip(out[patina, 0] * 0.88, 0, 255)
        out[patina, 1] = np.clip(out[patina, 1] * 1.16 + 4.0, 0, 255)
        out[patina, 2] = np.clip(out[patina, 2] * 1.10 + 2.0, 0, 255)

    return out


def pixelize_master(
    cutout_hi: Image.Image,
    target_h: int,
    n_colors: int = 48,
    add_ink_rim: bool = True,
    alpha_thresh: float = 0.48,
) -> Image.Image:
    """
    将高精抠图母版转为 100% 纯正、锐利、无糊边的 32-bit 像素精灵：
      - 预锐化微细节 + 薪王火纹/青铜绿锈保真提振（保证眼瞳、细火裂纹、铜绿缩放后依然清晰有层次）
      - Premultiplied LANCZOS 降采样 + 细火纹最大池化保真融合（防止 2px 细火纹被均值抹黑）
      - 硬二值化 Alpha 轮廓（零半透明脏边）
      - 48 色 MEDIANCUT 无抖动色板量化（把平滑渐变收束成干净的 32-bit 厚涂色块簇）
      - 炽金血瞳 / 薪王余烬极亮核心像素保护，不被量化压灰
    """
    tight = crop_tight(cutout_hi, pad=12)
    scale = target_h / float(tight.height)
    target_w = max(1, round(tight.width * scale))

    # 预微锐化 RGB 通道（不动 Alpha）
    rgb = tight.convert("RGB").filter(ImageFilter.UnsharpMask(radius=2.2, percent=90, threshold=2))
    a_ch = tight.getchannel("A")

    rgb_np = np.array(rgb, dtype=np.float32)
    a_np = np.array(a_ch, dtype=np.float32) / 255.0
    rgb_np = boost_ember_and_patina_for_downsample(rgb_np, a_np)

    # 单独提取细火纹高亮层做 3px MaxFilter 保真，防止眼瞳/胸甲炭丝缩小时被吃掉（排除惨白骨刺 b0>=82）
    r0, g0, b0 = rgb_np[:, :, 0], rgb_np[:, :, 1], rgb_np[:, :, 2]
    hot_hi = (a_np > 0.5) & (r0 > 162) & (g0 > 48) & (b0 < 82) & ((r0 - b0) > 95)
    ember_layer = np.zeros_like(rgb_np)
    ember_layer[hot_hi] = rgb_np[hot_hi]
    ember_im = Image.fromarray(np.clip(ember_layer, 0, 255).astype(np.uint8), "RGB")
    ember_im = ember_im.filter(ImageFilter.MaxFilter(3)).resize((target_w, target_h), Image.Resampling.BILINEAR)
    ember_s = np.array(ember_im, dtype=np.float32)

    # Premultiply 后做 LANCZOS 缩放，彻底消除边缘溢色
    premul = np.clip(rgb_np * a_np[:, :, None], 0, 255).astype(np.uint8)
    premul_im = Image.fromarray(premul, "RGB").resize((target_w, target_h), Image.Resampling.LANCZOS)
    a_small = a_ch.resize((target_w, target_h), Image.Resampling.LANCZOS)

    a_s = np.array(a_small, dtype=np.float32) / 255.0
    p_s = np.array(premul_im, dtype=np.float32)
    fg = a_s >= alpha_thresh  # 硬像素轮廓阈值

    # 反预乘恢复纯正前景色
    unpre = np.zeros_like(p_s)
    safe_a = np.maximum(a_s, 0.25)
    unpre[fg] = np.clip(p_s[fg] / safe_a[fg, None], 0, 255)

    # 把细火纹保真层按柔和权重回融到前景（让眼瞳与盔甲柴薪缝隙清晰闪出）
    hot_s = fg & (ember_s[:, :, 0] > 115) & ((ember_s[:, :, 0] - ember_s[:, :, 2]) > 55)
    if np.any(hot_s):
        unpre[hot_s] = np.maximum(unpre[hot_s], ember_s[hot_s] * 0.92)

    # 保护极亮发光像素（炽金眼瞳与薪王火核）
    emissive = fg & (unpre[:, :, 0] > 170) & ((unpre[:, :, 0] - unpre[:, :, 2]) > 68)
    emissive_rgb = unpre.copy()

    # 只对前景像素做 MEDIANCUT 量化（背景填前景暗色，避免挤占调色板）
    fg_rgb_u8 = np.clip(unpre, 0, 255).astype(np.uint8)
    quant_src = fg_rgb_u8.copy()
    quant_src[~fg] = np.array([18, 14, 22], dtype=np.uint8)
    q_im = Image.fromarray(quant_src, "RGB").quantize(
        colors=n_colors,
        method=Image.Quantize.MEDIANCUT,
        dither=Image.Dither.NONE,
    ).convert("RGB")
    q_np = np.array(q_im, dtype=np.uint8)

    # 还原发光核心像素（16 级步进保持硬像素感，同时保留炽烈亮度）
    if np.any(emissive):
        em_q = np.clip(np.round(emissive_rgb / 16.0) * 16.0, 0, 255).astype(np.uint8)
        q_np[emissive] = em_q[emissive]

    # 1px 暗墨外描边修整
    out = np.zeros((target_h + 4, target_w + 4, 4), dtype=np.uint8)
    out[2:-2, 2:-2, :3] = q_np
    out[2:-2, 2:-2, 3] = np.where(fg, 255, 0).astype(np.uint8)

    if add_ink_rim:
        mask = out[:, :, 3] > 0
        dil = np.zeros_like(mask)
        dil[1:, :] |= mask[:-1, :]
        dil[:-1, :] |= mask[1:, :]
        dil[:, 1:] |= mask[:, :-1]
        dil[:, :-1] |= mask[:, 1:]
        outer_rim = dil & (~mask)
        out[outer_rim] = np.array([11, 8, 15, 255], dtype=np.uint8)

    return crop_tight(Image.fromarray(out, "RGBA"), pad=2)


def compose_caesar_tomb_finale(p2_hi: Image.Image, turret_px: Image.Image) -> Image.Image:
    """
    在高精 1024px 母版上先压扁坍缩并熄灭 P2 血瞳，再经真像素管线降采，
    与真实 #3 悬浮青铜十字棺合成清晰度极高的实机版「JOJO 西撒同款天降永眠墓碑」1x 像素预览！
    """
    # 1. 在高精 cutout 上制作熄灭坍缩 P2 残骸（保留惨白颅骨/王冠/骨刺细节，绝不糊成一团）
    p2_tight = crop_tight(p2_hi, pad=12)
    arr = np.array(p2_tight, dtype=np.float32)
    fg = arr[:, :, 3] > 128
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    # 熄灭所有亮橙/炽金眼瞳与胸口火核 -> 冰冷死寂的深黑空洞眼眶
    hot = fg & (r > 135) & ((r - b) > 52)
    arr[hot, 0] = arr[hot, 0] * 0.22 + 12
    arr[hot, 1] = arr[hot, 1] * 0.16 + 9
    arr[hot, 2] = arr[hot, 2] * 0.20 + 13
    # 整体略压暗失活但保持惨白骨刺与铁冠清晰可读
    arr[fg, :3] *= 0.80
    p2_dead_hi = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    # 压扁为 44% 高度（高精平滑压扁后再走真像素化！）
    squashed_hi = p2_dead_hi.resize(
        (round(p2_dead_hi.width * 1.12), max(120, round(p2_dead_hi.height * 0.44))),
        Image.Resampling.LANCZOS,
    )
    p2_crushed = pixelize_master(squashed_hi, target_h=54, n_colors=38, add_ink_rim=True)

    # 2. 青铜十字棺冷却至将熄暗红余烬，并微倾 2.5 度显重砸惯性
    t_arr = np.array(turret_px, dtype=np.float32)
    tfg = t_arr[:, :, 3] > 0
    tr, tg, tb = t_arr[:, :, 0], t_arr[:, :, 1], t_arr[:, :, 2]
    thot = tfg & (tr > 155) & ((tr - tb) > 55)
    t_arr[thot, 0] *= 0.68
    t_arr[thot, 1] *= 0.40
    t_arr[thot, 2] *= 0.45
    t_cooled = Image.fromarray(np.clip(t_arr, 0, 255).astype(np.uint8), "RGBA")
    t_slammed = t_cooled.rotate(-2.5, resample=Image.Resampling.NEAREST, expand=True)

    # 3. 合成到画布：底部玄武岩砸裂纹 -> 压扁 P2 残骸（熄眼铁冠与骨爪从棺底露出）-> 青铜十字棺深插正中 -> 将熄火星
    cw, ch = 160, 140
    canvas = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)
    ground_y = 122

    cracks = [
        [(80, ground_y), (44, ground_y - 4), (16, ground_y + 2)],
        [(80, ground_y), (116, ground_y - 3), (144, ground_y + 4)],
        [(80, ground_y), (60, ground_y + 8), (32, ground_y + 11)],
        [(80, ground_y), (100, ground_y + 9), (128, ground_y + 12)],
    ]
    for pts in cracks:
        draw.line(pts, fill=(11, 8, 16, 235), width=2)
        draw.line([(x, y - 1) for x, y in pts], fill=(70, 70, 92, 170), width=1)

    px_x = (cw - p2_crushed.width) // 2 + 12
    px_y = ground_y - p2_crushed.height + 5
    canvas.alpha_composite(p2_crushed, (px_x, px_y))

    tx = (cw - t_slammed.width) // 2 - 6
    ty = ground_y - t_slammed.height + 16
    crop_h = min(t_slammed.height, (ground_y + 3) - ty)
    if crop_h > 0:
        t_part = t_slammed.crop((0, 0, t_slammed.width, crop_h))
        canvas.alpha_composite(t_part, (tx, ty))

    rubble = [
        (56, ground_y - 1, 8, 4), (67, ground_y + 1, 9, 4), (80, ground_y, 8, 4),
        (93, ground_y - 1, 7, 3), (47, ground_y + 3, 6, 3), (104, ground_y + 3, 7, 3),
    ]
    for rx, ry, rw, rh in rubble:
        draw.rectangle([rx, ry, rx + rw, ry + rh], fill=(40, 41, 58, 255), outline=(11, 8, 16, 255))
        draw.line([(rx + 1, ry + 1), (rx + rw - 1, ry + 1)], fill=(82, 85, 110, 255))

    sparks = [
        (68, ground_y - 5, (230, 88, 34, 255)),
        (86, ground_y - 9, (250, 142, 52, 255)),
        (60, ground_y - 20, (195, 58, 28, 225)),
        (92, ground_y - 28, (240, 110, 40, 215)),
        (74, ground_y - 44, (170, 48, 26, 185)),
        (50, ground_y - 7, (210, 68, 30, 235)),
    ]
    for sx, sy, col in sparks:
        draw.point((sx, sy), fill=col)

    return crop_tight(canvas, pad=2)


def main():
    # 1. 归档原始 1024x1024 Nano Banana 3 母版
    raw_imgs = {}
    for key, src in SRC_FILES.items():
        dst = MASTERS_DIR / f"master_{key}.jpg"
        shutil.copy2(src, dst)
        raw_imgs[key] = Image.open(dst).convert("RGB")
        # 同步高精母版到 bestiary_media（缩小至 640x640 方便 markdown 清晰速览且体积优雅）
        preview_hi = raw_imgs[key].resize((640, 640), Image.Resampling.LANCZOS)
        preview_hi.save(ARTIFACT_MEDIA / f"coffin_king_nb_master_{key}.png")

    # 2. 精准去背并生成 1x 游戏真像素母版
    cutouts = {k: extract_from_flat_slate(im) for k, im in raw_imgs.items()}
    for k, im in cutouts.items():
        crop_tight(im, pad=8).save(MASTERS_DIR / f"cutout_{k}.png")

    p1_px = pixelize_master(cutouts["p1"], target_h=124, n_colors=52, alpha_thresh=0.48)
    p2_px = pixelize_master(cutouts["p2"], target_h=128, n_colors=54, alpha_thresh=0.46)
    turret_px = pixelize_master(cutouts["turret"], target_h=104, n_colors=46, alpha_thresh=0.62)
    tomb_px = compose_caesar_tomb_finale(cutouts["p2"], turret_px)

    p1_px.save(OUT_CACHE / "coffin_king_nb_p1_1x.png")
    p2_px.save(OUT_CACHE / "coffin_king_nb_p2_1x.png")
    turret_px.save(OUT_CACHE / "coffin_king_nb_turret_1x.png")
    tomb_px.save(OUT_CACHE / "coffin_king_nb_tomb_1x.png")

    print(
        f"1x true-pixel sizes: P1={p1_px.size}, P2={p2_px.size}, "
        f"Turret={turret_px.size}, Tomb={tomb_px.size}"
    )

    # 3. 制作 3x 真像素近景卡片（放在真实游戏玄武岩地砖上，一眼验证像素簇干净度！）
    road = Image.open(ROAD_PATH).convert("RGBA")
    for name, spr in [
        ("p1", p1_px),
        ("p2", p2_px),
        ("turret", turret_px),
        ("tomb", tomb_px),
    ]:
        pad_x, pad_y = 20, 18
        cw = max(140, spr.width + pad_x * 2)
        ch = max(140, spr.height + pad_y * 2)
        bg = Image.new("RGBA", (cw, ch), (15, 13, 22, 255))
        for bx in range(0, cw, road.width):
            bg.paste(road, (bx, 0))
            if ch > road.height:
                bg.paste(road, (bx, road.height))
        # 脚底投地柔暗影
        sh_w = int(spr.width * 0.68)
        sh_h = max(8, sh_w // 5)
        sh = Image.new("RGBA", (sh_w, sh_h), (0, 0, 0, 0))
        ImageDraw.Draw(sh).ellipse([0, 0, sh_w - 1, sh_h - 1], fill=(6, 4, 12, 165))
        sx = (cw - spr.width) // 2
        sy = ch - spr.height - 12 if name != "turret" else (ch - spr.height) // 2 - 4
        if name != "turret":
            bg.alpha_composite(sh, ((cw - sh_w) // 2, sy + spr.height - sh_h // 2 - 2))
        else:
            bg.alpha_composite(sh, ((cw - sh_w) // 2, ch - sh_h - 8))
        bg.alpha_composite(spr, (sx, sy))
        zoom3 = bg.resize((cw * 3, ch * 3), Image.Resampling.NEAREST)
        zoom3.save(OUT_CACHE / f"coffin_king_nb_{name}_px3x.png")
        zoom3.save(ARTIFACT_MEDIA / f"coffin_king_nb_{name}_px3x.png")

    # 4. 制作 2x 全阵容玄武岩实机同框对比展板（Ash + 血墓剑骸 + 吊钟苦刑徒 + 新版四态 Boss）
    ash_f0 = Image.open(ASH_PATH).convert("RGBA").crop((0, 0, 96, 96))
    reaper_f0 = Image.open(REAPER_PATH).convert("RGBA").crop((0, 0, 96, 84))
    bell_f0 = Image.open(BELL_PATH).convert("RGBA").crop((0, 0, 112, 96))

    sw, sh_stage = 624, 348
    stage = Image.new("RGBA", (sw, sh_stage), (14, 11, 20, 255))
    for bx in range(0, sw, road.width):
        stage.paste(road, (bx, 0))
        stage.paste(road.crop((0, 80, road.width, 198)), (bx, 230))

    # 顶部微弱血月暗红光晕氛围
    ov = Image.new("RGBA", (sw, sh_stage), (0, 0, 0, 0))
    od = ImageDraw.Draw(ov)
    for y in range(44):
        a = int((1.0 - y / 44.0) * 85)
        od.line([(0, y), (sw, y)], fill=(45, 10, 18, a))
    stage = Image.alpha_composite(stage, ov)

    sd = ImageDraw.Draw(stage)
    row1_y = 160
    row2_y = 330
    sd.line([(0, row1_y), (sw, row1_y)], fill=(255, 212, 120, 70))
    sd.line([(0, row2_y), (sw, row2_y)], fill=(255, 212, 120, 70))
    sd.line([(0, 174), (sw, 174)], fill=(10, 8, 16, 255), width=2)

    def paste_unit(im: Image.Image, scale: float, foot_y: float, xc: int, floor_y: int, shadow_w: int):
        if shadow_w > 0:
            sh = Image.new("RGBA", (shadow_w, max(6, shadow_w // 4)), (0, 0, 0, 0))
            ImageDraw.Draw(sh).ellipse([0, 0, shadow_w - 1, sh.height - 1], fill=(6, 4, 12, 165))
            stage.alpha_composite(sh, (xc - shadow_w // 2, floor_y - sh.height // 2 + 1))
        nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
        s = im.resize((nw, nh), Image.Resampling.NEAREST)
        stage.alpha_composite(s, (xc - nw // 2, floor_y - round(foot_y * scale)))

    # Row 1: Ash | 血墓剑骸 | 吊钟苦刑徒 | 【P1 守棺苦行王 (Nano Banana 1x)】 | 【悬浮青铜十字棺】
    paste_unit(ash_f0, 0.62, 90, 42, row1_y, shadow_w=24)
    paste_unit(reaper_f0, 0.88, 72, 106, row1_y, shadow_w=26)
    paste_unit(bell_f0, 0.86, 82, 184, row1_y, shadow_w=34)
    paste_unit(p1_px, 1.0, p1_px.height - 4, 344, row1_y, shadow_w=88)
    paste_unit(turret_px, 0.92, turret_px.height, 524, row1_y - 24, shadow_w=46)

    # Row 2: Ash 对照 | 【P2 破棺秽渊 (Nano Banana 1x)】 | 【悬浮十字炮】 | 【西撒式永眠青铜棺墓碑】
    paste_unit(ash_f0, 0.62, 90, 46, row2_y, shadow_w=24)
    paste_unit(p2_px, 1.0, p2_px.height - 4, 218, row2_y, shadow_w=112)
    paste_unit(turret_px, 0.78, turret_px.height, 386, row2_y - 38, shadow_w=38)
    paste_unit(tomb_px, 0.96, tomb_px.height - 10, 528, row2_y, shadow_w=92)

    zoom2 = stage.resize((sw * 2, sh_stage * 2), Image.Resampling.NEAREST)
    zoom2.save(OUT_CACHE / "coffin_king_nb_showcase_2x.png")
    zoom2.save(ARTIFACT_MEDIA / "coffin_king_nb_showcase_2x.png")
    print("OK! Saved Nano Banana showcase & 3x pixel cards to:", ARTIFACT_MEDIA)


if __name__ == "__main__":
    main()
