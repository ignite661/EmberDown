"""
EmberDown · Act I「万魔殿」高颜值哥特命运星图资产生产管线：
- 采用 1841 卢浮宫百年公版名画 John Martin《Le Pandemonium》作为 16:9 横幅底画主体；
- 在顶部暗黑风暴云海中极克制、和谐地融隐 1861 百年公版 Gustave Doré《神曲·地狱篇》受难灵魂风暴暗纹；
- 自动生成 2.5D 鼠标视差深度图 starmap_act1_depth.png 与 RGB 三通道局部动态遮罩 starmap_act1_mask.png
  （R = 熔岩河热流与明灭 / G = 宏大柱廊火盆与天穹闪电 / B = 云海受难灵魂幽微呼吸）；
- 以 4x 超采样 PIL + NumPy + SciPy 精绘全套哥特雕版星徽图标、星盘节点底座、朱砂落印笔触环与古铜星轨压线。
"""

import json
import math
import shutil
import urllib.parse
import urllib.request
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import gaussian_filter

PROJECT_DIR = Path(r"d:\Godot\GodotProject\EmberDown")
RAW_CACHE = PROJECT_DIR / "Tools" / "raw_cache"
RAW_CACHE.mkdir(parents=True, exist_ok=True)

OUT_DIR = PROJECT_DIR / "Assets" / "Sprites" / "UI" / "StarMap"
OUT_DIR.mkdir(parents=True, exist_ok=True)

SCRATCH_DIR = Path(
    r"C:\Users\Administrator\.gemini\antigravity\brain\34ede8de-2f04-458d-aff2-f4f36b3a998a\scratch"
)
SCRATCH_DIR.mkdir(parents=True, exist_ok=True)

FALLBACK_REF_DIR = Path(
    r"C:\Users\Administrator\.gemini\antigravity\brain\34ede8de-2f04-458d-aff2-f4f36b3a998a\hell_refs"
)

HEADERS = {
    "User-Agent": "EmberDownArtPipeline/1.0 (https://github.com/ignite661/EmberDown)"
}


def ensure_wikimedia_file(cache_name: str, wiki_title: str, width: int, fallback_name: str) -> Path:
    dest = RAW_CACHE / cache_name
    if dest.exists() and dest.stat().st_size > 100_000:
        return dest

    params = urllib.parse.urlencode(
        {
            "action": "query",
            "titles": wiki_title,
            "prop": "imageinfo",
            "iiprop": "url|size",
            "iiurlwidth": str(width),
            "format": "json",
        }
    )
    api_url = f"https://commons.wikimedia.org/w/api.php?{params}"
    try:
        req = urllib.request.Request(api_url, headers=HEADERS)
        with urllib.request.urlopen(req, timeout=25) as resp:
            data = json.loads(resp.read().decode("utf-8"))
        page = next(iter(data["query"]["pages"].values()))
        ii = page["imageinfo"][0]
        img_url = ii.get("thumburl") or ii.get("url")
        req2 = urllib.request.Request(img_url, headers=HEADERS)
        with urllib.request.urlopen(req2, timeout=35) as r2:
            dest.write_bytes(r2.read())
        print(f"Downloaded {cache_name} ({dest.stat().st_size} bytes)")
        return dest
    except Exception as exc:
        print(f"Download fallback for {cache_name}: {exc}")
        fb = FALLBACK_REF_DIR / fallback_name
        if fb.exists():
            shutil.copy2(fb, dest)
            return dest
        raise


def smooth_noise(h: int, w: int, sigma: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    raw = rng.standard_normal((h, w)).astype(np.float32)
    sm = gaussian_filter(raw, sigma=sigma)
    mn, mx = sm.min(), sm.max()
    return (sm - mn) / max(1e-6, mx - mn)


def build_pandemonium_backdrop_pack():
    """制作 Act I《万魔殿》1920x1080 活体底画 + 深度图 + RGB 局部动效遮罩。"""
    W, H = 1920, 1080
    pand_path = ensure_wikimedia_file(
        "john_martin_pandemonium_2k.jpg",
        "File:Le Pandemonium - John Martin - Musée du Louvre Peintures RF 2006 21.jpg",
        2048,
        "03_john_martin_pandemonium.jpg",
    )
    dore_path = ensure_wikimedia_file(
        "dore_whirlwind_2k.jpg",
        "File:Gustave Doré - Dante Alighieri - Inferno - Plate 14 (Canto V - The hurricane of souls).jpg",
        1600,
        "01_dore_whirlwind_of_souls.jpg",
    )

    # 1. 裁切《万魔殿》为 16:9，完整保住顶部风暴天空、横贯柱廊、下方熔岩河与右侧孤高持盾剪影
    pand = Image.open(pand_path).convert("RGB")
    pw, ph = pand.size
    target_ratio = W / float(H)
    crop_h = int(round(pw / target_ratio))
    if crop_h <= ph:
        # 略微偏向中下方，保住完整熔岩河与柱廊，同时顶部仍留宽阔风暴暗云
        top = int(round((ph - crop_h) * 0.44))
        pand_crop = pand.crop((0, top, pw, top + crop_h))
    else:
        crop_w = int(round(ph * target_ratio))
        left = (pw - crop_w) // 2
        pand_crop = pand.crop((left, 0, left + crop_w, ph))
    pand_hd = pand_crop.resize((W, H), Image.Resampling.LANCZOS)
    base = np.asarray(pand_hd, dtype=np.float32) / 255.0

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx = xx / float(W - 1)
    ny = yy / float(H - 1)

    # 2. 电影级暗黑哥特星图压阶调色（保留卢浮宫真迹油画肌理，统一为黑曜炭黑 + 暗古铜 + 炽红熔岩）
    lum = 0.299 * base[:, :, 0] + 0.587 * base[:, :, 1] + 0.114 * base[:, :, 2]
    # 轻微 S 曲线深沉化暗部、保留火光层次
    graded = np.power(np.clip(base, 0.0, 1.0), 1.14)
    # 稍微压低中高饱和土黄，让冷炭暗影与血红熔岩对比更高级
    desat = lum[:, :, None] * np.array([0.92, 0.90, 0.96], dtype=np.float32)[None, None, :]
    graded = graded * 0.80 + desat * 0.20

    # 强化熔岩红暖感、压冷天空暗紫黑
    sky_zone = np.clip((0.46 - ny) / 0.34, 0.0, 1.0)
    lava_warmth = np.clip((base[:, :, 0] - base[:, :, 2] * 1.15) * 2.4, 0.0, 1.0) * np.clip(
        (ny - 0.50) / 0.24, 0.0, 1.0
    )
    graded[:, :, 0] *= 1.0 - sky_zone * 0.14 + lava_warmth * 0.24
    graded[:, :, 1] *= 1.0 - sky_zone * 0.10 + lava_warmth * 0.04
    graded[:, :, 2] *= 1.0 + sky_zone * 0.08 - lava_warmth * 0.18

    # 3. 和谐融隐 Gustave Doré《暴风中的受难灵魂》到顶部风暴暗云中（绝不抢主体、绝不破坏油画质感！）
    dore_img = Image.open(dore_path).convert("L")
    dw, dh = dore_img.size
    # 只裁取多雷画作中右上到中部的“灵魂旋涡带”，完全避开左侧悬崖与但丁剪影
    swirl_crop = dore_img.crop((int(dw * 0.36), int(dh * 0.02), int(dw * 0.96), int(dh * 0.50)))
    # 水平微微延展、逆时针微倾，顺着《万魔殿》风暴暗云的斜向走势自然流淌
    swirl_rot = swirl_crop.rotate(14.0, resample=Image.Resampling.BICUBIC, expand=True, fillcolor=0)
    swirl_w = int(W * 0.72)
    swirl_h = int(H * 0.44)
    swirl_rs = swirl_rot.resize((swirl_w, swirl_h), Image.Resampling.LANCZOS)

    dore_canvas = np.zeros((H, W), dtype=np.float32)
    paste_x = int(W * 0.08)
    paste_y = int(H * -0.02)
    src_arr = np.asarray(swirl_rs, dtype=np.float32) / 255.0

    # 只提取明亮的受难灵魂身躯线条，柔和过滤纯白噪点与深黑底
    souls_sig = np.clip((src_arr - 0.28) / 0.58, 0.0, 1.0)
    souls_sig = np.power(souls_sig, 1.25)
    # 给多雷贴片加极宽柔边羽化，完全消灭任何矩形边缘
    sy, sx = np.mgrid[0:swirl_h, 0:swirl_w].astype(np.float32)
    fx = np.sin(np.clip(sx / max(1.0, swirl_w - 1.0), 0.0, 1.0) * math.pi)
    fy = np.sin(np.clip(sy / max(1.0, swirl_h - 1.0), 0.0, 1.0) * math.pi)
    feather = np.power(np.clip(fx, 0.0, 1.0), 1.35) * np.power(np.clip(fy, 0.0, 1.0), 1.45)
    souls_masked = souls_sig * feather

    # 安全贴入全画布顶部暗云区
    y0 = max(0, paste_y)
    y1 = min(H, paste_y + swirl_h)
    x0 = max(0, paste_x)
    x1 = min(W, paste_x + swirl_w)
    sy0 = y0 - paste_y
    sx0 = x0 - paste_x
    dore_canvas[y0:y1, x0:x1] = souls_masked[sy0 : sy0 + (y1 - y0), sx0 : sx0 + (x1 - x0)]

    # 严格限制灵魂暗纹只浮现在《万魔殿》暗黑天空云海里（自动避开明亮的宫殿建筑与下方熔岩！）
    dark_cloud_gate = np.clip((0.26 - lum) / 0.18, 0.0, 1.0) * np.clip((0.46 - ny) / 0.22, 0.0, 1.0)
    dark_cloud_gate = gaussian_filter(dark_cloud_gate, sigma=14.0)
    spectral_souls = dore_canvas * dark_cloud_gate

    # 用极克制的灰烬暖铜 + 幽红雾色调融进天空（Opacity ~0.26，远看像风暴暗云，细看毛骨悚然！）
    soul_tint = np.array([0.78, 0.54, 0.45], dtype=np.float32)[None, None, :]
    soul_strength = 0.26
    graded = graded + spectral_souls[:, :, None] * soul_tint * soul_strength * (1.0 - graded * 0.65)

    # 4. 中央柔和墨纱阅读通道（不破坏两侧与上下的画作完整感，同时保证前景星轨与节点 100% 锐利可读）
    cx_dist = np.abs(nx - 0.50) / 0.46
    cy_dist = np.abs(ny - 0.50) / 0.34
    center_veil = np.exp(-(np.power(cx_dist, 2.6) * 0.85 + np.power(cy_dist, 2.2) * 1.15))
    # 中心压暗约 30%，深层画作依然清晰透出，但前景发光星轨对比度翻倍！
    ink_color = np.array([0.025, 0.022, 0.042], dtype=np.float32)[None, None, :]
    graded = graded * (1.0 - center_veil[:, :, None] * 0.36) + ink_color * (center_veil[:, :, None] * 0.36)

    # 四周电影暗角（轻微压暗边角，聚焦视心，不画硬黑框）
    rad = np.sqrt(((nx - 0.5) * 1.15) ** 2 + ((ny - 0.5) * 1.25) ** 2)
    vignette = np.clip((rad - 0.48) / 0.42, 0.0, 1.0)
    vignette = vignette * vignette * 0.58
    graded = graded * (1.0 - vignette[:, :, None]) + ink_color * vignette[:, :, None]

    # 微弱油画暗噪点质感统一
    grain = (smooth_noise(H, W, 1.2, 404) - 0.5) * 0.016
    graded = np.clip(graded + grain[:, :, None], 0.0, 1.0)

    bg_img = Image.fromarray((graded * 255.0).astype(np.uint8), mode="RGB")
    bg_img.save(OUT_DIR / "starmap_act1_bg.png", optimize=True)
    print("Saved starmap_act1_bg.png")

    # 5. 生成平滑 2.5D 鼠标深度视差图 (960x540)
    MW, MH = 960, 540
    myy, mxx = np.mgrid[0:MH, 0:MW].astype(np.float32)
    mnx = mxx / float(MW - 1)
    mny = myy / float(MH - 1)

    # 自上而下的景深渐变：天穹最远 -> 柱廊中远 -> 熔岩河中近 -> 右下前景山岩与持盾剪影最近
    depth = 0.10 + 0.58 * np.power(np.clip((mny - 0.18) / 0.82, 0.0, 1.0), 1.25)
    # 宏大柱廊建筑带微隆起
    temple_band = np.exp(-((mny - 0.48) / 0.14) ** 2) * np.clip(1.0 - np.abs(mnx - 0.45) * 1.1, 0.0, 1.0)
    depth += temple_band * 0.12
    # 右下前景山崖 + 叛逆剪影突出到最前景
    fg_cliff = np.exp(-(((mnx - 0.76) / 0.22) ** 2 + ((mny - 0.74) / 0.28) ** 2))
    fg_hero = np.exp(-(((mnx - 0.75) / 0.08) ** 2 + ((mny - 0.58) / 0.18) ** 2))
    depth += np.clip(fg_cliff * 0.34 + fg_hero * 0.28, 0.0, 0.42)
    depth = gaussian_filter(np.clip(depth, 0.04, 0.98), sigma=15.0)
    depth_u8 = (np.clip(depth, 0.0, 1.0) * 255.0).astype(np.uint8)
    Image.fromarray(depth_u8, mode="L").save(OUT_DIR / "starmap_act1_depth.png")
    print("Saved starmap_act1_depth.png")

    # 6. 生成三通道局部动效遮罩 (960x540 RGB)
    # R: 下方熔岩河热流与暗红脉动
    # G: 柱廊火盆群星点 + 右上天穹闪电裂隙
    # B: 顶部暗云中多雷受难灵魂幽微呼吸
    base_half = np.asarray(pand_hd.resize((MW, MH), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    lum_half = 0.299 * base_half[:, :, 0] + 0.587 * base_half[:, :, 1] + 0.114 * base_half[:, :, 2]

    # R 通道：熔岩火海（红度高且位于画面下半部分）
    red_excess = np.clip((base_half[:, :, 0] - base_half[:, :, 2] * 1.18) * 3.1, 0.0, 1.0)
    lava_region = np.clip((mny - 0.56) / 0.14, 0.0, 1.0)
    mask_r = np.clip(red_excess * np.clip((lum_half - 0.08) / 0.35, 0.0, 1.0) * lava_region * 1.4, 0.0, 1.0)
    mask_r = gaussian_filter(mask_r, sigma=3.0)

    # G 通道：柱廊一排亮火盆 + 右上角闪电
    brazier_band = np.exp(-((mny - 0.53) / 0.065) ** 2)
    brazier_pts = np.clip((lum_half - 0.34) / 0.30, 0.0, 1.0) * brazier_band
    lightning_zone = np.clip((mnx - 0.72) / 0.12, 0.0, 1.0) * np.clip((0.28 - mny) / 0.12, 0.0, 1.0)
    lightning_pts = np.clip((lum_half - 0.14) / 0.22, 0.0, 1.0) * lightning_zone
    mask_g = np.clip(brazier_pts * 1.25 + lightning_pts * 1.15, 0.0, 1.0)
    mask_g = gaussian_filter(mask_g, sigma=2.2)

    # B 通道：多雷灵魂风暴的平滑遮罩
    souls_half = np.asarray(
        Image.fromarray((np.clip(spectral_souls, 0.0, 1.0) * 255.0).astype(np.uint8), mode="L").resize(
            (MW, MH), Image.Resampling.LANCZOS
        ),
        dtype=np.float32,
    ) / 255.0
    mask_b = np.clip(gaussian_filter(souls_half, sigma=2.5) * 1.65, 0.0, 1.0)

    mask_rgb = np.stack([mask_r, mask_g, mask_b], axis=2)
    Image.fromarray((np.clip(mask_rgb, 0.0, 1.0) * 255.0).astype(np.uint8), mode="RGB").save(
        OUT_DIR / "starmap_act1_mask.png"
    )
    print("Saved starmap_act1_mask.png")
    return bg_img


def _draw_engraved_icon(size: int, draw_fn, out_name: str, accent=(236, 206, 148), glow_rgba=None):
    """4x 超采样精绘单色/双色古铜雕版哥特图标（自带柔和深暗底晕与微弱光晕，绝无锯齿）。"""
    S = size * 2  # 高清绘制再 Lanczos 降采样
    canvas = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(canvas)
    draw_fn(d, S, accent)

    # 先提取形状做柔和暗底阴影，再叠上微弱氛围外发光与精致本体
    arr = np.asarray(canvas, dtype=np.float32)
    alpha = arr[:, :, 3] / 255.0

    shadow_a = gaussian_filter(alpha, sigma=S * 0.032) * 0.85
    out = np.zeros((S, S, 4), dtype=np.float32)
    out[:, :, 0] = 6.0
    out[:, :, 1] = 5.0
    out[:, :, 2] = 12.0
    out[:, :, 3] = shadow_a * 255.0

    if glow_rgba is not None:
        ga = gaussian_filter(alpha, sigma=S * 0.055) * (glow_rgba[3] / 255.0)
        for c in range(3):
            out[:, :, c] = out[:, :, c] * (1.0 - ga) + glow_rgba[c] * ga
        out[:, :, 3] = np.maximum(out[:, :, 3], ga * 255.0)

    # 叠回雕版本体（带细腻纵向金属高光渐变）
    yy = np.linspace(0.0, 1.0, S, dtype=np.float32)[:, None]
    sheen = 1.12 - 0.24 * yy
    fg_rgb = np.clip(arr[:, :, :3] * sheen[:, :, None], 0.0, 255.0)
    fg_a = alpha[:, :, None]
    out_rgb = out[:, :, :3] * (1.0 - fg_a) + fg_rgb * fg_a
    out_a = np.clip(out[:, :, 3] * (1.0 - alpha) + arr[:, :, 3], 0.0, 255.0)
    merged = np.concatenate([out_rgb, out_a[:, :, None]], axis=2).astype(np.uint8)

    final_img = Image.fromarray(merged, mode="RGBA").resize((size, size), Image.Resampling.LANCZOS)
    final_img.save(OUT_DIR / out_name)
    return final_img


def _poly_star(cx, cy, r_outer, r_inner, points, rot_deg=-90.0):
    pts = []
    for i in range(points * 2):
        ang = math.radians(rot_deg + i * 180.0 / points)
        r = r_outer if i % 2 == 0 else r_inner
        pts.append((cx + math.cos(ang) * r, cy + math.sin(ang) * r))
    return pts


def build_star_icons_and_frames():
    """批量产出 4x 精雕哥特星徽、节点底座、手绘朱砂落印环与星轨古铜饰条。"""
    # 1. 节点星盘底座（休眠/未达 vs 当前可选高亮）
    def build_medallion(filename: str, rim_rgb, fill_rgb, fill_a, rays: bool):
        S = 128
        yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
        cx = cy = (S - 1) * 0.5
        dx, dy = xx - cx, yy - cy
        r = np.sqrt(dx * dx + dy * dy)
        ang = np.arctan2(dy, dx)

        arr = np.zeros((S, S, 4), dtype=np.float32)
        # 内黑曜圆盘
        disc = np.clip((43.0 - r) / 2.2, 0.0, 1.0)
        grad = 1.0 - 0.30 * (r / 44.0)
        arr[:, :, 0] = fill_rgb[0] * grad
        arr[:, :, 1] = fill_rgb[1] * grad
        arr[:, :, 2] = fill_rgb[2] * grad
        arr[:, :, 3] = disc * fill_a

        # 外细环 + 内刻线
        ring1 = np.exp(-((r - 43.0) / 1.65) ** 2)
        ring2 = np.exp(-((r - 36.5) / 1.0) ** 2) * 0.45
        ring = np.clip(ring1 + ring2, 0.0, 1.0)

        # 四向星盘菱锋刻度
        cardinal = np.power(np.maximum(np.abs(np.cos(ang)), np.abs(np.sin(ang))), 48.0)
        ticks = cardinal * np.exp(-((r - 48.0) / 5.5) ** 2) * 0.85

        glow = np.exp(-((r - 43.0) / 9.5) ** 2) * (0.48 if rays else 0.16)
        if rays:
            star8 = np.power(0.5 + 0.5 * np.cos(ang * 4.0), 12.0) * np.exp(-((r - 51.0) / 9.0) ** 2) * 0.65
            glow = np.clip(glow + star8, 0.0, 1.0)

        ink = np.clip(ring + ticks + glow, 0.0, 1.0)
        for c in range(3):
            arr[:, :, c] = arr[:, :, c] * (1.0 - ink) + rim_rgb[c] * ink
        arr[:, :, 3] = np.clip(np.maximum(arr[:, :, 3], ink * 245.0), 0.0, 255.0)
        Image.fromarray(arr.astype(np.uint8), mode="RGBA").save(OUT_DIR / filename)

    build_medallion("node_medallion_idle.png", (174, 152, 122), (14, 13, 24), 210.0, rays=False)
    build_medallion("node_medallion_reach.png", (246, 206, 136), (26, 16, 22), 225.0, rays=True)

    # 2. 选定 / 已清手绘朱砂炽金墨环（配合 Shader 或分段绘制做 0->360° 落印！）
    S = 128
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    cx = cy = (S - 1) * 0.5
    dx, dy = xx - cx, yy - cy
    r = np.sqrt(dx * dx + dy * dy)
    ang = np.arctan2(dy, dx)
    # 模拟古铜墨笔略带呼吸粗细与手绘微偏心
    wobble = 2.0 * np.sin(ang * 3.0 + 0.6) + 1.1 * np.cos(ang * 5.0 - 0.4)
    thickness = 2.3 + 0.9 * np.sin(ang * 2.0 + 1.1)
    ring_m = np.exp(-((r - (49.0 + wobble)) / thickness) ** 2)
    halo_m = np.exp(-((r - (49.0 + wobble)) / 7.5) ** 2) * 0.38
    grain = smooth_noise(S, S, 1.8, 707)
    brush = np.clip((ring_m * (0.78 + 0.35 * grain) + halo_m), 0.0, 1.0)
    stamp = np.zeros((S, S, 4), dtype=np.float32)
    stamp[:, :, 0] = 248.0
    stamp[:, :, 1] = 176.0
    stamp[:, :, 2] = 92.0
    stamp[:, :, 3] = brush * 245.0
    Image.fromarray(stamp.astype(np.uint8), mode="RGBA").save(OUT_DIR / "node_stamp_ring.png")

    # 3. 顶部 / 底部古铜星轨压线饰条 (1200x32)
    BW, BH = 1200, 32
    by, bx = np.mgrid[0:BH, 0:BW].astype(np.float32)
    bcx, bcy = (BW - 1) * 0.5, (BH - 1) * 0.5
    tx = bx / float(BW - 1)
    fade_x = np.power(np.maximum(0.0, np.sin(tx * math.pi)), 1.45)
    main_line = fade_x * np.exp(-((by - bcy) / 1.15) ** 2)
    sub_line = fade_x * 0.35 * (
        np.exp(-((by - (bcy - 5.0)) / 0.85) ** 2) + np.exp(-((by - (bcy + 5.0)) / 0.85) ** 2)
    )
    # 中央菱锋十字星徽 + 两侧微星点
    dd = np.abs(bx - bcx) / 16.0 + np.abs(by - bcy) / 8.5
    cdia = np.clip(1.0 - dd, 0.0, 1.0)
    cspark = np.exp(-(((bx - bcx) / 26.0) ** 2 + ((by - bcy) / 5.5) ** 2)) * 0.55
    dots = np.zeros((BH, BW), dtype=np.float32)
    for ox in (-160.0, -72.0, 72.0, 160.0):
        dots += np.clip(1.0 - (np.abs(bx - (bcx + ox)) / 4.5 + np.abs(by - bcy) / 3.5), 0.0, 1.0) * 0.85
    bar_s = np.clip(main_line * 0.90 + sub_line + cdia + cspark + dots, 0.0, 1.0)
    bar = np.zeros((BH, BW, 4), dtype=np.float32)
    bar[:, :, 0] = 228.0
    bar[:, :, 1] = 190.0
    bar[:, :, 2] = 132.0
    bar[:, :, 3] = bar_s * 225.0
    Image.fromarray(bar.astype(np.uint8), mode="RGBA").save(OUT_DIR / "scroll_ornament_bar.png")

    # 4. 八大房型 + 起点 + 巨型 Boss 精雕哥特图标
    # (a) 起点：铁拱门与微光灯火
    def draw_start(d, S, c):
        cx, cy = S * 0.5, S * 0.52
        w, h = S * 0.24, S * 0.30
        d.arc([cx - w, cy - h, cx + w, cy + h * 0.45], 180, 360, fill=c + (255,), width=int(S * 0.045))
        d.line([(cx - w, cy - h * 0.25), (cx - w, cy + h * 0.85)], fill=c + (255,), width=int(S * 0.045))
        d.line([(cx + w, cy - h * 0.25), (cx + w, cy + h * 0.85)], fill=c + (255,), width=int(S * 0.045))
        d.line([(cx - w * 1.35, cy + h * 0.85), (cx + w * 1.35, cy + h * 0.85)], fill=c + (255,), width=int(S * 0.042))
        d.polygon(_poly_star(cx, cy + h * 0.05, S * 0.12, S * 0.045, 4), fill=(255, 224, 165, 255))

    _draw_engraved_icon(96, draw_start, "icon_node_start.png", accent=(216, 206, 226), glow_rgba=(216, 206, 226, 70))

    # (b) 普通战斗：交叉哥特长剑
    def draw_combat(d, S, c):
        cx, cy = S * 0.5, S * 0.5
        for sgn in (-1, 1):
            ang = math.radians(-45 * sgn - 90)
            dx, dy = math.cos(ang), math.sin(ang)
            px, py = -dy, dx
            tip = (cx + dx * S * 0.33, cy + dy * S * 0.33)
            hilt = (cx - dx * S * 0.21, cy - dy * S * 0.21)
            pom = (cx - dx * S * 0.31, cy - dy * S * 0.31)
            bw = S * 0.036
            blade = [
                tip,
                (cx + dx * S * 0.20 + px * bw, cy + dy * S * 0.20 + py * bw),
                (hilt[0] + px * bw * 0.9, hilt[1] + py * bw * 0.9),
                (hilt[0] - px * bw * 0.9, hilt[1] - py * bw * 0.9),
                (cx + dx * S * 0.20 - px * bw, cy + dy * S * 0.20 - py * bw),
            ]
            d.polygon(blade, fill=c + (255,))
            # 十字护手
            gw = S * 0.11
            d.line(
                [(hilt[0] - px * gw, hilt[1] - py * gw), (hilt[0] + px * gw, hilt[1] + py * gw)],
                fill=(245, 214, 152, 255),
                width=int(S * 0.04),
            )
            d.line([hilt, pom], fill=(195, 165, 130, 255), width=int(S * 0.032))
            r_p = S * 0.038
            d.ellipse([pom[0] - r_p, pom[1] - r_p, pom[0] + r_p, pom[1] + r_p], fill=(245, 214, 152, 255))

    _draw_engraved_icon(96, draw_combat, "icon_node_combat.png", accent=(226, 218, 232), glow_rgba=(205, 185, 220, 60))

    # (c) 血月潮汐：残血弯月 + 三滴落血
    def draw_bloodtide(d, S, c):
        cx, cy = S * 0.5, S * 0.44
        r = S * 0.26
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=c + (255,))
        # 用透明抠出弯月内弧
        mask_img = Image.new("L", (S, S), 0)
        md = ImageDraw.Draw(mask_img)
        md.ellipse([cx - r, cy - r, cx + r, cy + r], fill=255)
        md.ellipse([cx - r * 0.52, cy - r * 1.18, cx + r * 1.12, cy + r * 0.52], fill=0)
        # 重绘弯月
        d.rectangle([0, 0, S, S], fill=(0, 0, 0, 0))
        d.bitmap((0, 0), mask_img, fill=c + (255,))
        # 三滴血潮微滴
        for ox, oy, sr in [(-0.14, 0.24, 0.055), (0.02, 0.30, 0.070), (0.17, 0.21, 0.052)]:
            tx, ty = cx + S * ox, cy + S * oy
            rad = S * sr
            d.polygon([(tx, ty - rad * 1.6), (tx + rad, ty + rad * 0.2), (tx - rad, ty + rad * 0.2)], fill=(255, 128, 152, 255))
            d.ellipse([tx - rad, ty - rad * 0.4, tx + rad, ty + rad * 1.2], fill=(255, 128, 152, 255))

    _draw_engraved_icon(96, draw_bloodtide, "icon_node_bloodtide.png", accent=(255, 102, 138), glow_rgba=(255, 62, 110, 110))

    # (d) 高压精英：凌厉弯角恶鬼颅骨（高颧骨、尖颌、锐利眉骨，一眼高危！）
    def draw_elite(d, S, c):
        cx, cy = S * 0.5, S * 0.55
        # 优雅外展双恶魔弯角
        for sgn in (-1, 1):
            horn = [
                (cx + sgn * S * 0.13, cy - S * 0.16),
                (cx + sgn * S * 0.27, cy - S * 0.23),
                (cx + sgn * S * 0.36, cy - S * 0.36),
                (cx + sgn * S * 0.30, cy - S * 0.43),
                (cx + sgn * S * 0.23, cy - S * 0.31),
                (cx + sgn * S * 0.10, cy - S * 0.24),
            ]
            d.polygon(horn, fill=(255, 146, 126, 255))
        # 窄长哥特颅骨轮廓（带凹陷颧弓）
        cranium = [
            (cx, cy - S * 0.27),
            (cx + S * 0.17, cy - S * 0.20),
            (cx + S * 0.22, cy - S * 0.04),
            (cx + S * 0.18, cy + S * 0.08),
            (cx + S * 0.11, cy + S * 0.14),
            (cx + S * 0.09, cy + S * 0.25),
            (cx + S * 0.04, cy + S * 0.28),
            (cx - S * 0.04, cy + S * 0.28),
            (cx - S * 0.09, cy + S * 0.25),
            (cx - S * 0.11, cy + S * 0.14),
            (cx - S * 0.18, cy + S * 0.08),
            (cx - S * 0.22, cy - S * 0.04),
            (cx - S * 0.17, cy - S * 0.20),
        ]
        d.polygon(cranium, fill=c + (255,))
        # 眉心暗纹与尖锐斜眼窝
        d.polygon([(cx, cy - S * 0.23), (cx + S * 0.024, cy - S * 0.10), (cx - S * 0.024, cy - S * 0.10)], fill=(28, 7, 15, 255))
        for sgn in (-1, 1):
            d.polygon(
                [
                    (cx + sgn * S * 0.035, cy - S * 0.01),
                    (cx + sgn * S * 0.165, cy - S * 0.085),
                    (cx + sgn * S * 0.155, cy + S * 0.035),
                    (cx + sgn * S * 0.055, cy + S * 0.055),
                ],
                fill=(22, 6, 14, 255),
            )
            # 炽烈瞳火
            d.polygon(
                [
                    (cx + sgn * S * 0.075, cy - S * 0.015),
                    (cx + sgn * S * 0.135, cy - S * 0.045),
                    (cx + sgn * S * 0.115, cy + S * 0.015),
                ],
                fill=(255, 232, 160, 255),
            )
        # 窄倒心鼻腔 + 尖锐獠牙缝
        d.polygon([(cx, cy + S * 0.04), (cx - S * 0.034, cy + S * 0.13), (cx, cy + S * 0.11), (cx + S * 0.034, cy + S * 0.13)], fill=(22, 6, 14, 255))
        for tx in (-0.055, 0.0, 0.055):
            d.line([(cx + S * tx, cy + S * 0.18), (cx + S * tx, cy + S * 0.28)], fill=(22, 6, 14, 255), width=int(S * 0.020))

    _draw_engraved_icon(96, draw_elite, "icon_node_elite.png", accent=(255, 86, 108), glow_rgba=(255, 36, 70, 125))

    # (e) 余烬篝火：优雅摇曳的哥特 S 曲线火舌 + 交叉余烬木柴
    def draw_campfire(d, S, c):
        cx, cy = S * 0.5, S * 0.56
        # 交叉木柴
        d.line([(cx - S * 0.25, cy + S * 0.23), (cx + S * 0.25, cy + S * 0.10)], fill=(184, 124, 84, 255), width=int(S * 0.046))
        d.line([(cx - S * 0.25, cy + S * 0.10), (cx + S * 0.25, cy + S * 0.23)], fill=(156, 100, 68, 255), width=int(S * 0.046))
        # 舞动主外焰（带左偏飘逸火尖与右侧小火舌）
        outer = [
            (cx - S * 0.03, cy - S * 0.40),
            (cx + S * 0.07, cy - S * 0.22),
            (cx + S * 0.11, cy - S * 0.10),
            (cx + S * 0.19, cy - S * 0.18),
            (cx + S * 0.22, cy - S * 0.02),
            (cx + S * 0.16, cy + S * 0.12),
            (cx, cy + S * 0.15),
            (cx - S * 0.16, cy + S * 0.12),
            (cx - S * 0.23, cy - S * 0.04),
            (cx - S * 0.16, cy - S * 0.17),
            (cx - S * 0.11, cy - S * 0.09),
            (cx - S * 0.08, cy - S * 0.26),
        ]
        d.polygon(outer, fill=c + (255,))
        # 炽金内芯火舌
        inner = [
            (cx - S * 0.01, cy - S * 0.21),
            (cx + S * 0.08, cy - S * 0.04),
            (cx + S * 0.09, cy + S * 0.08),
            (cx, cy + S * 0.12),
            (cx - S * 0.10, cy + S * 0.07),
            (cx - S * 0.08, cy - S * 0.07),
        ]
        d.polygon(inner, fill=(255, 234, 158, 255))
        # 两颗升腾火星
        d.polygon(_poly_star(cx + S * 0.12, cy - S * 0.30, S * 0.038, S * 0.016, 4), fill=(255, 224, 148, 235))
        d.polygon(_poly_star(cx - S * 0.17, cy - S * 0.27, S * 0.030, S * 0.013, 4), fill=(255, 198, 120, 220))

    _draw_engraved_icon(96, draw_campfire, "icon_node_campfire.png", accent=(255, 138, 56), glow_rgba=(255, 114, 34, 125))

    # (f) 黑市商人：哥特提灯 / 贪婪天平
    def draw_shop(d, S, c):
        cx, cy = S * 0.5, S * 0.52
        # 顶部提环与横梁
        d.ellipse([cx - S * 0.06, cy - S * 0.35, cx + S * 0.06, cy - S * 0.23], outline=c + (255,), width=int(S * 0.032))
        d.line([(cx - S * 0.27, cy - S * 0.21), (cx + S * 0.27, cy - S * 0.21)], fill=c + (255,), width=int(S * 0.038))
        d.line([(cx, cy - S * 0.23), (cx, cy + S * 0.24)], fill=c + (255,), width=int(S * 0.036))
        d.line([(cx - S * 0.14, cy + S * 0.24), (cx + S * 0.14, cy + S * 0.24)], fill=c + (255,), width=int(S * 0.044))
        # 两侧秤盘
        for sgn in (-1, 1):
            px = cx + sgn * S * 0.24
            py = cy + S * 0.04
            d.line([(px, cy - S * 0.20), (px - S * 0.09, py)], fill=c + (220,), width=int(S * 0.022))
            d.line([(px, cy - S * 0.20), (px + S * 0.09, py)], fill=c + (220,), width=int(S * 0.022))
            d.chord([px - S * 0.11, py - S * 0.05, px + S * 0.11, py + S * 0.09], 0, 180, fill=(185, 232, 255, 255))

    _draw_engraved_icon(96, draw_shop, "icon_node_shop.png", accent=(118, 204, 255), glow_rgba=(76, 178, 255, 115))

    # (g) 中期喘息大宝箱：冠顶鎏金圣棺宝箱
    def draw_treasure(d, S, c):
        cx, cy = S * 0.5, S * 0.54
        # 拱形箱盖
        d.rounded_rectangle([cx - S * 0.28, cy - S * 0.22, cx + S * 0.28, cy - S * 0.03], radius=int(S * 0.08), fill=c + (255,))
        # 箱身
        d.rectangle([cx - S * 0.26, cy - S * 0.02, cx + S * 0.26, cy + S * 0.23], fill=(214, 166, 78, 255))
        # 锻铁中缝与竖条
        d.line([(cx - S * 0.28, cy - S * 0.02), (cx + S * 0.28, cy - S * 0.02)], fill=(38, 22, 14, 255), width=int(S * 0.034))
        for ox in (-0.16, 0.16):
            d.line([(cx + S * ox, cy - S * 0.21), (cx + S * ox, cy + S * 0.23)], fill=(255, 232, 168, 255), width=int(S * 0.028))
        # 中央菱形星扣
        d.polygon(_poly_star(cx, cy - S * 0.01, S * 0.095, S * 0.052, 4), fill=(255, 246, 206, 255))
        # 顶部三道微光射线
        for ang_deg in (-125, -90, -55):
            a = math.radians(ang_deg)
            d.line(
                [(cx + math.cos(a) * S * 0.24, cy - S * 0.06 + math.sin(a) * S * 0.24),
                 (cx + math.cos(a) * S * 0.34, cy - S * 0.06 + math.sin(a) * S * 0.34)],
                fill=(255, 236, 170, 225),
                width=int(S * 0.026),
            )

    _draw_engraved_icon(96, draw_treasure, "icon_node_treasure.png", accent=(255, 214, 108), glow_rgba=(255, 196, 72, 130))

    # (h) 问号奇遇：雕版哥特问号 + 荆棘新月
    def draw_event(d, S, c):
        cx, cy = S * 0.5, S * 0.50
        w = int(S * 0.065)
        d.arc([cx - S * 0.16, cy - S * 0.29, cx + S * 0.16, cy - S * 0.01], 195, 45, fill=c + (255,), width=w)
        d.line([(cx + S * 0.11, cy - S * 0.06), (cx, cy + S * 0.05), (cx, cy + S * 0.13)], fill=c + (255,), width=w)
        d.polygon(_poly_star(cx, cy + S * 0.25, S * 0.062, S * 0.036, 4), fill=(238, 208, 255, 255))
        # 两侧细新月饰纹
        d.arc([cx - S * 0.33, cy - S * 0.26, cx - S * 0.11, cy + S * 0.24], 105, 255, fill=(180, 130, 224, 190), width=int(S * 0.024))
        d.arc([cx + S * 0.11, cy - S * 0.26, cx + S * 0.33, cy + S * 0.24], -75, 75, fill=(180, 130, 224, 190), width=int(S * 0.024))

    _draw_engraved_icon(96, draw_event, "icon_node_event.png", accent=(198, 146, 255), glow_rgba=(168, 102, 245, 115))

    # (i) 神谕关（Oracle · 高回报标志房！）：全视圣眼 + 十字圣星光环
    def draw_oracle(d, S, c):
        cx, cy = S * 0.5, S * 0.5
        # 圣芒十字星底
        d.polygon(_poly_star(cx, cy, S * 0.38, S * 0.11, 4), fill=(255, 224, 142, 235))
        d.polygon(_poly_star(cx, cy, S * 0.25, S * 0.08, 4, rot_deg=-45.0), fill=(224, 174, 255, 210))
        # 中央杏仁圣眼
        eye = [
            (cx - S * 0.24, cy),
            (cx - S * 0.10, cy - S * 0.11),
            (cx + S * 0.10, cy - S * 0.11),
            (cx + S * 0.24, cy),
            (cx + S * 0.10, cy + S * 0.11),
            (cx - S * 0.10, cy + S * 0.11),
        ]
        d.polygon(eye, fill=(32, 18, 46, 255))
        d.line(eye + [eye[0]], fill=(255, 238, 186, 255), width=int(S * 0.032))
        d.ellipse([cx - S * 0.075, cy - S * 0.075, cx + S * 0.075, cy + S * 0.075], fill=(255, 222, 132, 255))
        d.ellipse([cx - S * 0.032, cy - S * 0.032, cx + S * 0.032, cy + S * 0.032], fill=(28, 14, 38, 255))

    _draw_engraved_icon(108, draw_oracle, "icon_node_oracle.png", accent=(255, 222, 138), glow_rgba=(255, 198, 110, 145))

    # (j) 关底巨型 Boss 徽章：熔炉屠夫铁冠双巨角魔徽（极具威压感与雕版锐度！）
    def draw_boss(d, S, c):
        cx, cy = S * 0.5, S * 0.53
        # 背后哥特荆棘尖冠光环
        d.polygon(_poly_star(cx, cy - S * 0.02, S * 0.44, S * 0.33, 8, rot_deg=-90.0), fill=(112, 18, 28, 185))
        d.ellipse([cx - S * 0.33, cy - S * 0.35, cx + S * 0.33, cy + S * 0.31], outline=(242, 158, 102, 220), width=int(S * 0.018))
        # 双巨型内卷重角
        for sgn in (-1, 1):
            big_horn = [
                (cx + sgn * S * 0.14, cy - S * 0.14),
                (cx + sgn * S * 0.34, cy - S * 0.19),
                (cx + sgn * S * 0.41, cy - S * 0.36),
                (cx + sgn * S * 0.31, cy - S * 0.44),
                (cx + sgn * S * 0.27, cy - S * 0.30),
                (cx + sgn * S * 0.09, cy - S * 0.23),
            ]
            d.polygon(big_horn, fill=(255, 164, 112, 255))
        # 顶部三尖铁棘王冠
        crown = [
            (cx - S * 0.14, cy - S * 0.20),
            (cx - S * 0.10, cy - S * 0.35),
            (cx - S * 0.04, cy - S * 0.25),
            (cx, cy - S * 0.41),
            (cx + S * 0.04, cy - S * 0.25),
            (cx + S * 0.10, cy - S * 0.35),
            (cx + S * 0.14, cy - S * 0.20),
        ]
        d.polygon(crown, fill=(246, 198, 126, 255))
        # 熔炉锻铁尖面具颅首
        d.polygon(
            [
                (cx, cy - S * 0.25),
                (cx + S * 0.21, cy - S * 0.14),
                (cx + S * 0.23, cy + S * 0.02),
                (cx + S * 0.14, cy + S * 0.21),
                (cx, cy + S * 0.33),
                (cx - S * 0.14, cy + S * 0.21),
                (cx - S * 0.23, cy + S * 0.02),
                (cx - S * 0.21, cy - S * 0.14),
            ],
            fill=c + (255,),
        )
        # 暗铁中脊刻线与阴森眼裂
        d.line([(cx, cy - S * 0.24), (cx, cy + S * 0.28)], fill=(36, 7, 14, 255), width=int(S * 0.022))
        for sgn in (-1, 1):
            d.polygon(
                [
                    (cx + sgn * S * 0.035, cy - S * 0.02),
                    (cx + sgn * S * 0.18, cy - S * 0.09),
                    (cx + sgn * S * 0.16, cy + S * 0.03),
                    (cx + sgn * S * 0.055, cy + S * 0.04),
                ],
                fill=(24, 5, 10, 255),
            )
            d.polygon(
                [
                    (cx + sgn * S * 0.065, cy - S * 0.02),
                    (cx + sgn * S * 0.145, cy - S * 0.055),
                    (cx + sgn * S * 0.125, cy + S * 0.008),
                ],
                fill=(255, 232, 148, 255),
            )
        # 熔炉面甲纵栅气口
        for tx in (-0.08, -0.035, 0.035, 0.08):
            d.line([(cx + S * tx, cy + S * 0.11), (cx + S * tx, cy + S * 0.23)], fill=(24, 5, 10, 255), width=int(S * 0.020))

    _draw_engraved_icon(168, draw_boss, "icon_node_boss.png", accent=(246, 74, 88), glow_rgba=(255, 34, 58, 155))
    print("Saved all StarMap icons & medallions.")


def build_preview_sheet(bg_img: Image.Image):
    """输出一张直观的预览拼接图到 scratch 便于验收底画和谐度与图标精细度。"""
    W, H = 1280, 900
    sheet = Image.new("RGB", (W, H), (10, 9, 16))
    bg_thumb = bg_img.resize((1240, 698), Image.Resampling.LANCZOS)
    sheet.paste(bg_thumb, (20, 16))

    icon_names = [
        "node_medallion_idle.png",
        "node_medallion_reach.png",
        "node_stamp_ring.png",
        "icon_node_start.png",
        "icon_node_combat.png",
        "icon_node_bloodtide.png",
        "icon_node_elite.png",
        "icon_node_campfire.png",
        "icon_node_shop.png",
        "icon_node_treasure.png",
        "icon_node_event.png",
        "icon_node_oracle.png",
        "icon_node_boss.png",
    ]
    x = 24
    y = 740
    for name in icon_names:
        ic = Image.open(OUT_DIR / name).convert("RGBA").resize((84, 84), Image.Resampling.LANCZOS)
        sheet.paste(ic, (x, y), ic)
        x += 95
    sheet.save(SCRATCH_DIR / "starmap_assets_preview.png")
    print(f"Saved preview sheet: {SCRATCH_DIR / 'starmap_assets_preview.png'}")


if __name__ == "__main__":
    bg = build_pandemonium_backdrop_pack()
    build_star_icons_and_frames()
    build_preview_sheet(bg)
