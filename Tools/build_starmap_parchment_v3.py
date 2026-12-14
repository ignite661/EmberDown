"""
EmberDown · 路线 B「万魔殿暖褐铜版水印羊皮古卷 × 纯黑粗犷手绘涂鸦 × 朱砂红印」资产工坊 (v3)：
- 彻底抛弃暗沉 AI 金属图标与灰糊对比度！
- 1. 泛黄焦边羊皮古卷底画 (starmap_act1_bg.png, 1920x1080 RGBA)：
     真实多尺度羊皮纤维、茶渍旧斑、折叠暗痕、不规则焦灼撕裂边缘（撕边外透出深邃暗影）；
     将 1841 卢浮宫公版《万魔殿》与顶部多雷受难灵魂风暴转为极高雅的「16 世纪暖褐铜版蚀刻水印」
     柔和印进羊皮纸纤维深处——保住高明度纸面底色，让前景纯黑涂鸦形成核爆级明暗对比！
- 2. 配套羊皮卷烛光/蚀刻遮罩 (starmap_act1_mask.png) 与微起伏纸面深度图 (starmap_act1_depth.png)。
- 3. 10 枚纯黑粗犷羽笔涂鸦星徽（零 AI 金属塑料感！）：
     自研手绘沾水羽笔引擎（有机抖动 + 笔压粗细起伏 + 飞白纸齿 + 轻微墨晕 + 极克制朱砂红/金箔点睛），
     一眼 0.1 秒识别，完美对齐《杀戮尖塔》的高级涂鸦感与暗黑《神曲》气质！
- 4. 鲜红朱砂毛笔落印圈 (node_stamp_ring.png) 与暗墨古铜分割压线 (scroll_ornament_bar.png)。
"""

import math
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter

PROJECT_DIR = Path(r"d:\Godot\GodotProject\EmberDown")
RAW_CACHE = PROJECT_DIR / "Tools" / "raw_cache"
OUT_DIR = PROJECT_DIR / "Assets" / "Sprites" / "UI" / "StarMap"
OUT_DIR.mkdir(parents=True, exist_ok=True)
SCRATCH_DIR = Path(
    r"C:\Users\Administrator\.gemini\antigravity\brain\34ede8de-2f04-458d-aff2-f4f36b3a998a\scratch"
)
SCRATCH_DIR.mkdir(parents=True, exist_ok=True)


def smooth_noise(h: int, w: int, sigma: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    raw = rng.standard_normal((h, w)).astype(np.float32)
    sm = gaussian_filter(raw, sigma=sigma)
    mn, mx = sm.min(), sm.max()
    return (sm - mn) / max(1e-6, mx - mn)


def fbm_noise(h: int, w: int, sigmas, weights, seed_base: int) -> np.ndarray:
    acc = np.zeros((h, w), dtype=np.float32)
    wsum = 0.0
    for i, (s, wt) in enumerate(zip(sigmas, weights)):
        acc += smooth_noise(h, w, s, seed_base + i * 37) * wt
        wsum += wt
    return acc / max(1e-6, wsum)


# ═══════════════════════════════════════════════════════════════════════════
# 1. 泛黄焦边羊皮古卷 + 暖褐铜版蚀刻《万魔殿》× 多雷魂云底画
# ═══════════════════════════════════════════════════════════════════════════
def build_parchment_pandemonium_scroll():
    W, H = 1920, 1080
    pand_path = RAW_CACHE / "john_martin_pandemonium_2k.jpg"
    dore_path = RAW_CACHE / "dore_whirlwind_2k.jpg"

    # 裁切《万魔殿》为 16:9（严格保持与 ActMapGenerator 地理锚点一致的裁切窗口！）
    pand = Image.open(pand_path).convert("RGB")
    pw, ph = pand.size
    target_ratio = W / float(H)
    crop_h = int(round(pw / target_ratio))
    top = int(round((ph - crop_h) * 0.44))
    pand_hd = pand.crop((0, top, pw, top + crop_h)).resize((W, H), Image.Resampling.LANCZOS)
    p_arr = np.asarray(pand_hd, dtype=np.float32) / 255.0
    p_lum = 0.299 * p_arr[:, :, 0] + 0.587 * p_arr[:, :, 1] + 0.114 * p_arr[:, :, 2]

    # 多雷受难灵魂风暴（柔和提取放进上方天穹留白）
    dore = Image.open(dore_path).convert("L")
    dw, dh = dore.size
    swirl = dore.crop((int(dw * 0.36), int(dh * 0.02), int(dw * 0.96), int(dh * 0.50)))
    swirl = swirl.rotate(14.0, resample=Image.Resampling.BICUBIC, expand=True, fillcolor=0)
    sw, sh = int(W * 0.72), int(H * 0.44)
    swirl_arr = np.asarray(swirl.resize((sw, sh), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    sy, sx = np.mgrid[0:sh, 0:sw].astype(np.float32)
    feather = (
        np.power(np.clip(np.sin(sx / max(1.0, sw - 1.0) * math.pi), 0.0, 1.0), 1.3)
        * np.power(np.clip(np.sin(sy / max(1.0, sh - 1.0) * math.pi), 0.0, 1.0), 1.4)
    )
    souls_sig = np.power(np.clip((swirl_arr - 0.26) / 0.56, 0.0, 1.0), 1.15) * feather

    dore_canvas = np.zeros((H, W), dtype=np.float32)
    px0, py0 = int(W * 0.08), int(H * -0.02)
    y0, y1 = max(0, py0), min(H, py0 + sh)
    x0, x1 = max(0, px0), min(W, px0 + sw)
    dore_canvas[y0:y1, x0:x1] = souls_sig[y0 - py0 : y1 - py0, x0 - px0 : x1 - px0]

    # 1.1 生成真实古羊皮纸基底（高明度暖骨羊皮色 + 茶渍暗斑 + 纵横细纤维 + 旧卷折痕）
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx = xx / float(W - 1)
    ny = yy / float(H - 1)

    macro = fbm_noise(H, W, [95.0, 38.0, 14.0], [0.50, 0.32, 0.18], 501)
    micro = fbm_noise(H, W, [4.5, 1.4], [0.55, 0.45], 601)
    # 细微横向羊皮纤维感
    fiber_h = gaussian_filter(np.random.default_rng(701).standard_normal((H, W)).astype(np.float32), sigma=(0.8, 12.0))
    fiber_h = (fiber_h - fiber_h.min()) / max(1e-6, fiber_h.max() - fiber_h.min())

    # 中心温暖明亮的羊皮骨米色 (#e4d4b4)，边缘自然做旧呈茶褐 (#bfa47c)
    rad = np.sqrt(((nx - 0.50) * 1.12) ** 2 + ((ny - 0.50) * 1.24) ** 2)
    age_vignette = np.clip((rad - 0.30) / 0.45, 0.0, 1.0)
    age_vignette = np.power(age_vignette, 1.35)

    # 三道极克制的古卷垂直折痕阴影（就像真正折过的航海/教堂羊皮卷！）
    creases = np.zeros((H, W), dtype=np.float32)
    for cx_pos in (0.27, 0.51, 0.74):
        creases += np.exp(-((nx - cx_pos) / 0.0045) ** 2) * 0.055
    creases += np.exp(-((ny - 0.52) / 0.0055) ** 2) * 0.032

    # 偶发微小老化墨点（Foxing spots）
    speck_raw = smooth_noise(H, W, 2.2, 818)
    foxing = np.clip((speck_raw - 0.78) / 0.22, 0.0, 1.0) * 0.16

    paper = np.zeros((H, W, 3), dtype=np.float32)
    # 浅暖骨羊皮基准色（足够亮！保证纯黑粗笔涂鸦拥有核爆级对比度！）
    base_r = 0.875 - age_vignette * 0.145 + (macro - 0.5) * 0.095 + (micro - 0.5) * 0.038 + (fiber_h - 0.5) * 0.025
    base_g = 0.808 - age_vignette * 0.168 + (macro - 0.5) * 0.092 + (micro - 0.5) * 0.036 + (fiber_h - 0.5) * 0.022
    base_b = 0.672 - age_vignette * 0.185 + (macro - 0.5) * 0.088 + (micro - 0.5) * 0.032 + (fiber_h - 0.5) * 0.018

    darken_fx = creases + foxing
    paper[:, :, 0] = np.clip(base_r - darken_fx * 0.48, 0.0, 1.0)
    paper[:, :, 1] = np.clip(base_g - darken_fx * 0.54, 0.0, 1.0)
    paper[:, :, 2] = np.clip(base_b - darken_fx * 0.62, 0.0, 1.0)

    # 1.2 将《万魔殿》转化为 16 世纪「暖褐铜版蚀刻插画水印」柔和印进羊皮纸纤维！
    # 提取《万魔殿》的真实明暗块面 + 蚀刻高反差轮廓线条（保留柱廊、熔岩河、持盾剪影与巨塔！）
    p_blur = gaussian_filter(p_lum, sigma=5.5)
    p_detail = np.clip((p_blur - p_lum) * 3.8, 0.0, 1.0)  # 暗线轮廓与建筑阴影雕线
    p_shadow = np.power(np.clip(1.0 - p_lum * 1.45, 0.0, 1.0), 1.35)  # 宏大黑曜暗影体块
    # 边缘区域蚀刻浓润（约 0.44），正中央路线穿行区克制退隐（约 0.26），既有鲜明万魔殿版画肌理又保住黑墨涂鸦绝对对比！
    center_relief = np.exp(-(((nx - 0.50) / 0.42) ** 2 + ((ny - 0.49) / 0.30) ** 2))
    etch_gain = 0.44 - center_relief * 0.17

    # 把多雷灵魂风暴也作为暖褐铜版线纹印入纸卷上方天空区
    dore_etch = dore_canvas * np.clip((0.46 - ny) / 0.22, 0.0, 1.0) * 0.32

    etch_ink = np.clip((p_shadow * 0.52 + p_detail * 0.90) * etch_gain + dore_etch, 0.0, 0.52)
    # 暖棕铜版蚀刻墨色 (#452d1c) 以正片叠底感渗入羊皮纤维
    sepia_ink = np.array([0.28, 0.18, 0.11], dtype=np.float32)[None, None, :]
    parchment = paper * (1.0 - etch_ink[:, :, None]) + (paper * sepia_ink) * etch_ink[:, :, None]

    # 熔岩河在羊皮纸底纹里染出一缕极淡雅的暗赭红/铁锈水彩旧晕（与下方纯黑涂鸦绝不打架，反添神曲地狱气息！）
    lava_excess = np.clip((p_arr[:, :, 0] - p_arr[:, :, 2] * 1.15) * 2.6, 0.0, 1.0) * np.clip((ny - 0.58) / 0.15, 0.0, 1.0)
    lava_wash = gaussian_filter(lava_excess, sigma=4.0) * 0.22
    parchment[:, :, 0] = np.clip(parchment[:, :, 0] * (1.0 - lava_wash * 0.12) + 0.68 * lava_wash * 0.22, 0.0, 1.0)
    parchment[:, :, 1] = np.clip(parchment[:, :, 1] * (1.0 - lava_wash * 0.42), 0.0, 1.0)
    parchment[:, :, 2] = np.clip(parchment[:, :, 2] * (1.0 - lava_wash * 0.58), 0.0, 1.0)

    # 1.3 焦灼撕裂古卷轮廓（四周不规则波浪撕边 + 烧焦深褐碳化卷边 + 卷外深渊阴影）
    edge_n1 = smooth_noise(H, W, 28.0, 911)
    edge_n2 = smooth_noise(H, W, 7.5, 912)
    tear_jitter = (edge_n1 - 0.5) * 0.026 + (edge_n2 - 0.5) * 0.011

    left_edge = 0.020 + tear_jitter
    right_edge = 0.980 + tear_jitter
    top_edge = 0.032 + tear_jitter * 1.25
    bot_edge = 0.968 + tear_jitter * 1.25

    dist_l = nx - left_edge
    dist_r = right_edge - nx
    dist_t = ny - top_edge
    dist_b = bot_edge - ny
    min_dist = np.minimum(np.minimum(dist_l, dist_r), np.minimum(dist_t, dist_b))

    # 纸张实体 Alpha（在撕裂线处锐利自然裁断）
    scroll_mask = np.clip((min_dist + 0.002) / 0.004, 0.0, 1.0)
    # 焦灼卷边碳化烘烤色带（距边缘 0..0.042 内层层烤焦：深褐 -> 烟焦 -> 暖琥珀）
    char_band = np.exp(-np.maximum(0.0, min_dist) / 0.014) * scroll_mask
    toast_band = np.exp(-np.maximum(0.0, min_dist) / 0.042) * scroll_mask

    char_rgb = np.array([0.16, 0.095, 0.065], dtype=np.float32)[None, None, :]
    toast_rgb = np.array([0.52, 0.37, 0.23], dtype=np.float32)[None, None, :]
    parchment = parchment * (1.0 - toast_band[:, :, None] * 0.42) + toast_rgb * (toast_band[:, :, None] * 0.42)
    parchment = parchment * (1.0 - char_band[:, :, None] * 0.76) + char_rgb * (char_band[:, :, None] * 0.76)

    # 羊皮卷外侧柔和深暗底影（极暗炭黑，让古卷像真实摊开在黑夜冥墓桌面之上！）
    outer_bg = np.zeros((H, W, 3), dtype=np.float32)
    outer_bg[:, :, 0] = 0.038 + p_arr[:, :, 0] * 0.08
    outer_bg[:, :, 1] = 0.030 + p_arr[:, :, 1] * 0.06
    outer_bg[:, :, 2] = 0.046 + p_arr[:, :, 2] * 0.08
    # 古卷向暗底投下的立体折页阴影
    drop_shadow = np.exp(-np.maximum(0.0, -min_dist) / 0.018) * (1.0 - scroll_mask)
    outer_bg *= (1.0 - drop_shadow[:, :, None] * 0.75)

    final_rgb = outer_bg * (1.0 - scroll_mask[:, :, None]) + parchment * scroll_mask[:, :, None]

    # 纸卷内侧绘一圈极细古书手绘双黑细边框（略带抖动，像 16 世纪航海古卷内框，绝不刻板！）
    in_b = np.minimum(np.minimum(nx - (left_edge + 0.016), (right_edge - 0.016) - nx),
                      np.minimum(ny - (top_edge + 0.022), (bot_edge - 0.022) - ny))
    frame_line = np.exp(-((in_b) / 0.0011) ** 2) * scroll_mask * 0.32
    frame_line2 = np.exp(-((in_b - 0.0055) / 0.0008) ** 2) * scroll_mask * 0.16
    f_ink = np.clip(frame_line + frame_line2, 0.0, 0.40) * (0.65 + 0.35 * micro)

    # 1.3b 左下静谧留白区 16 世纪铜版蚀刻风玫瑰罗盘（位于起点下方、避开所有节点与罗马刻度！）
    rose_cx, rose_cy = 0.074 * W, 0.695 * H
    rdx = xx - rose_cx
    rdy = yy - rose_cy
    rr = np.hypot(rdx, rdy)
    rang = np.arctan2(rdy, rdx)
    rose_r = 0.046 * H
    # 双细圆刻度环 + 16 等分细齿
    ring_out = np.exp(-((rr - rose_r) / 1.35) ** 2)
    ring_in = np.exp(-((rr - rose_r * 0.78) / 1.05) ** 2) * 0.72
    tick_band = ((rr >= rose_r * 0.78) & (rr <= rose_r)).astype(np.float32)
    ticks = tick_band * np.power(np.abs(np.cos(rang * 8.0)), 18.0) * 0.55
    # 主四向（东西南北）修长菱针 + 斜四向次针
    card_ang = np.abs(((rang + math.pi / 4.0) % (math.pi / 2.0)) - math.pi / 4.0)
    card_r_max = rose_r * 1.18 * np.clip(1.0 - card_ang / 0.24, 0.0, 1.0)
    card_star = np.clip((card_r_max - rr) / 2.2, 0.0, 1.0)
    # 铜版明暗半面分割（左暗右淡，纯正古典航海图风玫瑰！）
    card_half = ((np.sin(rang * 4.0) > 0.0).astype(np.float32) * 0.65 + 0.35) * card_star
    diag_ang = np.abs(((rang) % (math.pi / 2.0)) - math.pi / 4.0)
    diag_r_max = rose_r * 0.76 * np.clip(1.0 - diag_ang / 0.22, 0.0, 1.0)
    diag_star = np.clip((diag_r_max - rr) / 2.2, 0.0, 1.0) * 0.62
    center_dot = np.exp(-((rr) / 4.2) ** 2) * 0.85
    compass_mask = np.clip(ring_out + ring_in + ticks + card_half + diag_star + center_dot, 0.0, 1.0)
    compass_ink = compass_mask * scroll_mask * 0.26 * (0.72 + 0.28 * micro)

    total_orn = np.clip(f_ink + compass_ink, 0.0, 0.44)
    final_rgb = final_rgb * (1.0 - total_orn[:, :, None]) + np.array([0.16, 0.10, 0.065])[None, None, :] * total_orn[:, :, None]

    bg_img = Image.fromarray((np.clip(final_rgb, 0.0, 1.0) * 255.0).astype(np.uint8), mode="RGB")
    bg_img.save(OUT_DIR / "starmap_act1_bg.png", optimize=True)
    print("Saved parchment starmap_act1_bg.png")

    # 1.4 配套纸面微起伏深度图 & RGB 蚀刻唤醒遮罩 (960x540)
    MW, MH = 960, 540
    # 深度图：卷纸略微前凸，折痕微凹，卷外远退，用于极雅致的 2.5D 纸卷微倾斜视差
    depth_half = np.asarray(
        Image.fromarray((np.clip(0.25 + scroll_mask * 0.55 - creases * 2.5, 0.0, 1.0) * 255).astype(np.uint8), mode="L")
        .resize((MW, MH), Image.Resampling.LANCZOS),
        dtype=np.float32,
    )
    depth_half = gaussian_filter(depth_half, sigma=8.0)
    Image.fromarray(np.clip(depth_half, 0, 255).astype(np.uint8), mode="L").save(OUT_DIR / "starmap_act1_depth.png")

    # Mask: R = 羊皮纸下方熔岩暗红蚀刻带 / G = 焦灼纸卷边缘余烬微温 / B = 顶部多雷受难灵魂蚀刻区
    r_half = np.asarray(Image.fromarray((np.clip(lava_wash * 4.2, 0, 1) * 255).astype(np.uint8), mode="L").resize((MW, MH), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    g_half = np.asarray(Image.fromarray((np.clip(char_band * 1.1, 0, 1) * 255).astype(np.uint8), mode="L").resize((MW, MH), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    b_half = np.asarray(Image.fromarray((np.clip(dore_etch * 4.0, 0, 1) * 255).astype(np.uint8), mode="L").resize((MW, MH), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    mask_rgb = np.stack([gaussian_filter(r_half, 2.0), gaussian_filter(g_half, 2.0), gaussian_filter(b_half, 2.5)], axis=2)
    Image.fromarray((np.clip(mask_rgb, 0, 1) * 255).astype(np.uint8), mode="RGB").save(OUT_DIR / "starmap_act1_mask.png")

    # 1.5 古卷用纯墨暗褐分割压线 (scroll_ornament_bar.png, 1200x32)
    BW, BH = 1200, 32
    by, bx = np.mgrid[0:BH, 0:BW].astype(np.float32)
    bcx, bcy = (BW - 1) * 0.5, (BH - 1) * 0.5
    tx = bx / float(BW - 1)
    bar_noise = smooth_noise(BH, BW, 2.2, 922)
    wob = (smooth_noise(BH, BW, 12.0, 923) - 0.5) * 1.3
    fade_x = np.power(np.maximum(0.0, np.sin(tx * math.pi)), 1.35)
    line_m = fade_x * np.exp(-((by - (bcy + wob)) / 1.45) ** 2) * (0.72 + 0.35 * bar_noise)
    # 中央手绘黑墨四芒星菱
    dd = np.abs(bx - bcx) / 14.0 + np.abs(by - bcy) / 8.0
    cdia = np.clip(1.0 - dd, 0.0, 1.0)
    dots = np.zeros((BH, BW), dtype=np.float32)
    for ox in (-150.0, -68.0, 68.0, 150.0):
        dots += np.clip(1.0 - np.hypot((bx - (bcx + ox)) / 3.4, (by - bcy) / 3.4), 0.0, 1.0) * 0.85
    bs = np.clip(line_m * 0.88 + cdia + dots, 0.0, 1.0)
    bar = np.zeros((BH, BW, 4), dtype=np.uint8)
    bar[:, :, 0] = 32
    bar[:, :, 1] = 22
    bar[:, :, 2] = 16
    bar[:, :, 3] = np.clip(bs * 225.0, 0, 255).astype(np.uint8)
    Image.fromarray(bar, mode="RGBA").save(OUT_DIR / "scroll_ornament_bar.png")
    return bg_img


# ═══════════════════════════════════════════════════════════════════════════
# 2. 自研真实沾水羽笔 / 粗黑涂鸦墨迹引擎（零 AI 塑料感，纯正杀戮尖塔手绘墨感！）
# ═══════════════════════════════════════════════════════════════════════════
class DipPenCanvas:
    def __init__(self, size: int = 320, seed: int = 42):
        self.S = size
        self.rng = np.random.default_rng(seed)
        self.layers = []  # list of (mask_f32, rgb_tuple)
        self.tooth = smooth_noise(size, size, 1.6, seed + 500)
        self.bleed = smooth_noise(size, size, 4.2, seed + 700)

    def _new_mask(self):
        return np.zeros((self.S, self.S), dtype=np.float32)

    def stroke_polyline(self, pts_norm, width_px: float, color=(22, 15, 12), wobble: float = 2.2, taper: bool = True, closed: bool = False):
        """以真实手绘沾水羽笔绘制一段有机变粗细、带手抖与两端尖锋的墨线。"""
        pts = [(x * self.S, y * self.S) for (x, y) in pts_norm]
        if closed:
            pts = pts + [pts[0]]
        if len(pts) < 2:
            return

        # 沿整条折线高密度采样并叠加平滑手抖
        sampled = []
        total_len = 0.0
        for i in range(len(pts) - 1):
            x0, y0 = pts[i]
            x1, y1 = pts[i + 1]
            seg_len = math.hypot(x1 - x0, y1 - y0)
            steps = max(2, int(seg_len / 1.5))
            for k in range(steps):
                t = k / float(steps)
                sampled.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, total_len + seg_len * t))
            total_len += seg_len
        sampled.append((pts[-1][0], pts[-1][1], total_len))

        phase = float(self.rng.uniform(0, 6.28))
        phase2 = float(self.rng.uniform(0, 6.28))
        mask = self._new_mask()
        yy, xx = np.mgrid[0:self.S, 0:self.S].astype(np.float32)

        n = len(sampled)
        for i, (px, py, dist_acc) in enumerate(sampled):
            u = dist_acc / max(1e-5, total_len)
            # 模拟真实笔压：两端轻提尖锋，中段蓄墨饱满，偶有轻微手颤
            press = (0.38 + 0.72 * math.sin(u * math.pi) ** 0.55) if (taper and not closed) else (0.85 + 0.18 * math.sin(u * 9.0 + phase))
            press *= (0.86 + 0.24 * math.sin(u * 13.0 + phase2))
            rad = max(1.4, width_px * 0.5 * press)

            # 垂直于切线方向的轻微手工抖动
            nx_p, ny_p = sampled[min(n - 1, i + 1)][0] - sampled[max(0, i - 1)][0], sampled[min(n - 1, i + 1)][1] - sampled[max(0, i - 1)][1]
            ln = math.hypot(nx_p, ny_p) + 1e-5
            perpx, perpy = -ny_p / ln, nx_p / ln
            jit = (math.sin(u * 11.0 + phase) * 0.65 + math.cos(u * 23.0 + phase2) * 0.35) * wobble
            cx = px + perpx * jit
            cy = py + perpy * jit

            x0 = max(0, int(cx - rad - 3))
            x1 = min(self.S, int(cx + rad + 4))
            y0 = max(0, int(cy - rad - 3))
            y1 = min(self.S, int(cy + rad + 4))
            if x1 <= x0 or y1 <= y0:
                continue
            d2 = (xx[y0:y1, x0:x1] - cx) ** 2 + (yy[y0:y1, x0:x1] - cy) ** 2
            dab = np.clip((rad + 1.2 - np.sqrt(d2)) / 2.0, 0.0, 1.0)
            mask[y0:y1, x0:x1] = np.maximum(mask[y0:y1, x0:x1], dab)

        self.layers.append((mask, color))

    def stroke_arc(self, cx, cy, rx, ry, deg0, deg1, width_px: float, color=(22, 15, 12), wobble: float = 2.0, taper: bool = True, steps: int = 36):
        pts = []
        for i in range(steps + 1):
            a = math.radians(deg0 + (deg1 - deg0) * (i / float(steps)))
            pts.append((cx + math.cos(a) * rx, cy + math.sin(a) * ry))
        self.stroke_polyline(pts, width_px, color=color, wobble=wobble, taper=taper, closed=False)

    def fill_blob(self, pts_norm, color=(22, 15, 12), alpha_scale: float = 1.0, rough: float = 2.0):
        """粗糙手工涂鸦实心墨块（带毛边渗墨，绝不光滑呆板）。"""
        from PIL import ImageDraw
        tmp = Image.new("L", (self.S, self.S), 0)
        d = ImageDraw.Draw(tmp)
        pts = [(x * self.S, y * self.S) for (x, y) in pts_norm]
        d.polygon(pts, fill=255)
        m = np.asarray(tmp, dtype=np.float32) / 255.0
        # 给实心墨块加有机粗边抖动
        m_blur = gaussian_filter(m, sigma=rough)
        edge = np.clip((m_blur + (self.bleed - 0.5) * 0.28 - 0.42) / 0.22, 0.0, 1.0) * alpha_scale
        self.layers.append((edge, color))

    def ink_dot(self, cx, cy, radius_px: float, color=(22, 15, 12), alpha_scale: float = 1.0):
        yy, xx = np.mgrid[0:self.S, 0:self.S].astype(np.float32)
        d = np.hypot(xx - cx * self.S, yy - cy * self.S)
        m = np.clip((radius_px + (self.bleed - 0.5) * 3.0 - d) / 2.2, 0.0, 1.0) * alpha_scale
        self.layers.append((m, color))

    def render(self, out_size: int, out_path: Path, subtle_parchment_halo: bool = True) -> Image.Image:
        out_rgb = np.zeros((self.S, self.S, 3), dtype=np.float32)
        out_a = np.zeros((self.S, self.S), dtype=np.float32)

        for raw_m, col in self.layers:
            # 模拟羊皮纸齿飞白：边缘吃纸不匀、内芯墨黑浓厚！
            tooth_mod = np.where(raw_m > 0.72, 1.0, 0.72 + 0.45 * self.tooth)
            m = np.clip(raw_m * tooth_mod, 0.0, 1.0)
            c = np.array(col, dtype=np.float32) / 255.0
            # 标准 Alpha 混合叠墨
            new_a = m + out_a * (1.0 - m)
            safe_a = np.maximum(new_a, 1e-6)
            out_rgb = (c[None, None, :] * m[:, :, None] + out_rgb * out_a[:, :, None] * (1.0 - m[:, :, None])) / safe_a[:, :, None]
            out_a = new_a

        if subtle_parchment_halo:
            # 给纯黑涂鸦背后垫一圈极柔的亮羊皮光晕（保证即便落到《万魔殿》较暗蚀刻柱廊上依然如刀刻般锐利跳脱！）
            halo = gaussian_filter(out_a, sigma=self.S * 0.036) * 0.62
            halo_rgb = np.array([0.89, 0.82, 0.68], dtype=np.float32)[None, None, :]
            fg = out_a[:, :, None]
            final_rgb = halo_rgb * (1.0 - fg) + out_rgb * fg
            final_a = np.clip(halo * (1.0 - out_a) + out_a, 0.0, 1.0)
        else:
            final_rgb, final_a = out_rgb, out_a

        rgba = np.concatenate([final_rgb, final_a[:, :, None]], axis=2)
        img = Image.fromarray((np.clip(rgba, 0.0, 1.0) * 255.0).astype(np.uint8), mode="RGBA")
        img = img.resize((out_size, out_size), Image.Resampling.LANCZOS)
        img.save(out_path)
        return img


INK = (22, 14, 11)        # 铁胆浓黑墨水
INK_SOFT = (52, 36, 26)   # 淡炭排线阴影墨
RED_INK = (176, 28, 34)   # 鲜明朱砂血墨（精英/血月/Boss 惊魂点睛！）
GOLD_WASH = (196, 134, 34)  # 温润古金水彩点晕（宝箱/神谕/篝火内芯）


def build_all_ink_doodle_icons():
    icons = []

    # 1. 普通战斗：粗犷手绘交叉双剑涂鸦（极干脆、一秒认出！）
    c = DipPenCanvas(320, seed=11)
    for sgn in (-1, 1):
        # 剑身斜向双刃粗笔
        x0, y0 = 0.5 - sgn * 0.28, 0.78
        x1, y1 = 0.5 + sgn * 0.30, 0.20
        c.stroke_polyline([(x0, y0), (x1, y1)], 18.5, INK, wobble=2.4, taper=True)
        # 手绘十字护手
        hx, hy = 0.5 - sgn * 0.17, 0.67
        gx0, gy0 = hx - sgn * 0.105, hy - 0.105
        gx1, gy1 = hx + sgn * 0.105, hy + 0.105
        c.stroke_polyline([(gx0, gy0), (gx1, gy1)], 15.5, INK, wobble=1.8, taper=True)
        c.ink_dot(x0 - sgn * 0.03, y0 + 0.03, 11.0, INK)
    icons.append(("icon_node_combat.png", c.render(128, OUT_DIR / "icon_node_combat.png")))

    # 2. 血月潮汐：粗黑弯月涂鸦 + 三滴鲜明朱砂红血墨滴！
    c = DipPenCanvas(320, seed=12)
    c.stroke_arc(0.50, 0.44, 0.27, 0.27, 35, 255, 20.0, INK, wobble=2.6, taper=True)
    c.stroke_arc(0.58, 0.38, 0.22, 0.22, 70, 225, 13.0, INK, wobble=2.0, taper=True)
    # 弯月内腹粗排线阴影
    for k in range(4):
        yy_h = 0.33 + k * 0.075
        c.stroke_polyline([(0.26, yy_h), (0.37, yy_h + 0.02)], 5.5, INK_SOFT, wobble=1.2)
    # 三滴醒目朱砂血墨滴落
    for tx, ty, tr in [(0.38, 0.72, 12.0), (0.53, 0.80, 15.0), (0.67, 0.69, 11.0)]:
        c.fill_blob([(tx, ty - 0.085), (tx + 0.042, ty + 0.01), (tx, ty + 0.045), (tx - 0.042, ty + 0.01)], RED_INK, rough=1.8)
        c.stroke_polyline([(tx, ty - 0.08), (tx, ty + 0.02)], 6.0, INK, wobble=1.0)
    icons.append(("icon_node_bloodtide.png", c.render(128, OUT_DIR / "icon_node_bloodtide.png")))

    # 3. 高压精英：狂野粗黑弯角恶鬼颅骨涂鸦 + 血红灼眼！
    c = DipPenCanvas(320, seed=13)
    # 双只张扬粗黑恶魔弯角（外展上卷，一眼杀气！）
    for sgn in (-1, 1):
        c.stroke_polyline(
            [(0.5 + sgn * 0.14, 0.36), (0.5 + sgn * 0.32, 0.26), (0.5 + sgn * 0.38, 0.11), (0.5 + sgn * 0.27, 0.18)],
            16.5, INK, wobble=2.5, taper=True,
        )
        c.stroke_polyline([(0.5 + sgn * 0.14, 0.38), (0.5 + sgn * 0.31, 0.28), (0.5 + sgn * 0.37, 0.13)], 11.0, RED_INK, wobble=1.8, taper=True)
    # 粗犷骷髅外框与下颌
    c.stroke_arc(0.50, 0.48, 0.22, 0.21, 175, 365, 17.0, INK, wobble=2.4, taper=False)
    c.stroke_polyline([(0.29, 0.48), (0.33, 0.66), (0.38, 0.72), (0.38, 0.84)], 15.0, INK, wobble=2.0)
    c.stroke_polyline([(0.71, 0.48), (0.67, 0.66), (0.62, 0.72), (0.62, 0.84)], 15.0, INK, wobble=2.0)
    c.stroke_polyline([(0.37, 0.84), (0.63, 0.84)], 13.0, INK, wobble=1.8)
    # 狰狞锯齿牙缝
    for tx in (0.44, 0.50, 0.56):
        c.stroke_polyline([(tx, 0.73), (tx, 0.85)], 8.5, INK, wobble=1.0, taper=False)
    # 凶恶红黑眼窝 + 倒三角鼻裂
    for sgn in (-1, 1):
        c.fill_blob([(0.5 + sgn * 0.05, 0.52), (0.5 + sgn * 0.18, 0.45), (0.5 + sgn * 0.16, 0.57)], INK, rough=1.8)
        c.ink_dot(0.5 + sgn * 0.115, 0.51, 9.5, RED_INK)
    c.fill_blob([(0.50, 0.58), (0.46, 0.68), (0.54, 0.68)], INK, rough=1.5)
    icons.append(("icon_node_elite.png", c.render(136, OUT_DIR / "icon_node_elite.png")))

    # 4. 余烬篝火：经典杀戮尖塔感粗黑手绘营火涂鸦 + 一点暖金火芯水彩！
    c = DipPenCanvas(320, seed=14)
    # 暖金火芯轻染
    c.fill_blob([(0.50, 0.30), (0.66, 0.58), (0.58, 0.72), (0.42, 0.72), (0.34, 0.58)], GOLD_WASH, alpha_scale=0.68, rough=3.2)
    # 粗黑交叉原木柴堆
    c.stroke_polyline([(0.20, 0.82), (0.80, 0.68)], 18.0, INK, wobble=2.2, taper=False)
    c.stroke_polyline([(0.20, 0.68), (0.80, 0.82)], 18.0, INK, wobble=2.2, taper=False)
    # 灵动粗黑外焰涂鸦线条（S 曲线火舌 + 旁侧跃火）
    c.stroke_polyline(
        [(0.34, 0.68), (0.26, 0.52), (0.37, 0.38), (0.35, 0.46), (0.49, 0.16), (0.57, 0.36), (0.64, 0.31), (0.72, 0.52), (0.65, 0.68)],
        16.5, INK, wobble=2.8, taper=True,
    )
    c.stroke_polyline([(0.44, 0.66), (0.46, 0.45), (0.54, 0.54), (0.55, 0.66)], 10.5, RED_INK, wobble=1.8, taper=True)
    c.ink_dot(0.32, 0.24, 6.5, INK)
    c.ink_dot(0.69, 0.22, 5.5, RED_INK)
    icons.append(("icon_node_campfire.png", c.render(128, OUT_DIR / "icon_node_campfire.png")))

    # 5. 黑市商人：粗犷手绘鼓囊钱袋 + 绳结古币涂鸦（比细天平缩小时清晰 10 倍！）
    c = DipPenCanvas(320, seed=15)
    c.fill_blob([(0.34, 0.42), (0.66, 0.42), (0.76, 0.70), (0.65, 0.84), (0.35, 0.84), (0.24, 0.70)], GOLD_WASH, alpha_scale=0.35, rough=3.0)
    # 袋口荷叶边与粗绳结
    c.stroke_polyline([(0.36, 0.20), (0.44, 0.33), (0.52, 0.18), (0.58, 0.33), (0.66, 0.21)], 15.0, INK, wobble=2.2)
    c.stroke_polyline([(0.34, 0.36), (0.66, 0.36)], 16.5, INK, wobble=1.6, taper=False)
    # 鼓鼓囊囊的钱袋外轮廓
    c.stroke_polyline(
        [(0.38, 0.36), (0.23, 0.58), (0.24, 0.76), (0.38, 0.85), (0.62, 0.85), (0.76, 0.76), (0.77, 0.58), (0.62, 0.36)],
        17.5, INK, wobble=2.6, taper=False,
    )
    # 袋身正中粗黑菱形古币记号
    c.stroke_polyline([(0.50, 0.48), (0.60, 0.61), (0.50, 0.74), (0.40, 0.61)], 11.0, INK, wobble=1.5, closed=True)
    c.stroke_polyline([(0.50, 0.52), (0.50, 0.70)], 8.5, INK, wobble=1.0)
    icons.append(("icon_node_shop.png", c.render(128, OUT_DIR / "icon_node_shop.png")))

    # 6. 中期喘息圣棺大宝箱：粗黑重铆钉宝箱涂鸦 + 金箔水彩微光 + 四周星芒线！
    c = DipPenCanvas(320, seed=16)
    c.fill_blob([(0.20, 0.44), (0.80, 0.44), (0.78, 0.79), (0.22, 0.79)], GOLD_WASH, alpha_scale=0.72, rough=2.5)
    # 拱形箱盖
    c.stroke_arc(0.50, 0.48, 0.30, 0.20, 180, 360, 17.5, INK, wobble=2.2, taper=False)
    # 箱身方框与中腰铁带
    c.stroke_polyline([(0.20, 0.48), (0.80, 0.48)], 16.5, INK, wobble=1.8, taper=False)
    c.stroke_polyline([(0.22, 0.48), (0.23, 0.80), (0.77, 0.80), (0.78, 0.48)], 17.0, INK, wobble=2.2, taper=False)
    # 两条铁箍 + 中央锁扣
    c.stroke_polyline([(0.34, 0.31), (0.34, 0.80)], 11.0, INK, wobble=1.5, taper=False)
    c.stroke_polyline([(0.66, 0.31), (0.66, 0.80)], 11.0, INK, wobble=1.5, taper=False)
    c.fill_blob([(0.44, 0.44), (0.56, 0.44), (0.55, 0.60), (0.45, 0.60)], INK, rough=1.5)
    c.ink_dot(0.50, 0.52, 6.5, GOLD_WASH)
    # 顶部三道手绘欢快光芒撇笔
    for ang_d in (-128, -90, -52):
        a = math.radians(ang_d)
        c.stroke_polyline([(0.50 + math.cos(a) * 0.26, 0.44 + math.sin(a) * 0.26),
                           (0.50 + math.cos(a) * 0.38, 0.44 + math.sin(a) * 0.38)], 9.5, INK, wobble=1.2)
    icons.append(("icon_node_treasure.png", c.render(144, OUT_DIR / "icon_node_treasure.png")))

    # 7. 问号奇遇：粗犷泼墨感经典大问号涂鸦（顺时针上拱 195°->395°，超级鲜明！）
    c = DipPenCanvas(320, seed=17)
    c.stroke_arc(0.49, 0.33, 0.19, 0.17, 195, 398, 25.0, INK, wobble=2.6, taper=True, steps=36)
    c.stroke_polyline([(0.65, 0.41), (0.52, 0.53), (0.49, 0.65)], 22.0, INK, wobble=2.2, taper=True)
    # 下方粗重菱形墨点
    c.fill_blob([(0.49, 0.73), (0.56, 0.81), (0.49, 0.89), (0.42, 0.81)], INK, rough=1.5)
    icons.append(("icon_node_event.png", c.render(128, OUT_DIR / "icon_node_event.png")))

    # 8. 稀世神谕圣堂：粗黑日轮圣十字 + 全视之眼手绘木刻 + 古金虹膜点睛！
    c = DipPenCanvas(320, seed=18)
    # 十字圣光粗笔
    c.stroke_polyline([(0.50, 0.10), (0.50, 0.90)], 16.5, INK, wobble=2.2, taper=True)
    c.stroke_polyline([(0.12, 0.50), (0.88, 0.50)], 15.5, INK, wobble=2.2, taper=True)
    # 四斜向细光芒线
    for sgnx in (-1, 1):
        for sgny in (-1, 1):
            c.stroke_polyline([(0.50 + sgnx * 0.13, 0.50 + sgny * 0.13),
                               (0.50 + sgnx * 0.28, 0.50 + sgny * 0.28)], 8.5, INK_SOFT, wobble=1.4)
    # 中央全视杏仁圣眼（亮金水彩眼底 + 粗黑眼睑 + 浓黑眼瞳）
    c.fill_blob([(0.24, 0.50), (0.50, 0.34), (0.76, 0.50), (0.50, 0.66)], GOLD_WASH, alpha_scale=0.80, rough=2.2)
    c.stroke_polyline([(0.22, 0.50), (0.37, 0.37), (0.50, 0.34), (0.63, 0.37), (0.78, 0.50)], 14.5, INK, wobble=1.8)
    c.stroke_polyline([(0.22, 0.50), (0.37, 0.63), (0.50, 0.66), (0.63, 0.63), (0.78, 0.50)], 14.5, INK, wobble=1.8)
    c.ink_dot(0.50, 0.50, 22.0, INK)
    c.ink_dot(0.50, 0.50, 9.0, RED_INK)
    icons.append(("icon_node_oracle.png", c.render(144, OUT_DIR / "icon_node_oracle.png")))

    # 9. 关底 Boss 熔炉屠夫：满幅狂野木刻炭笔重角铁冠熔炉魔首（224x224，尖塔级关底大草图！）
    c = DipPenCanvas(384, seed=19)
    # 背后淡红朱砂残缺魔环 + 炭笔爆发射线
    c.stroke_arc(0.50, 0.54, 0.40, 0.37, 22, 338, 11.0, RED_INK, wobble=4.5, taper=True, steps=44)
    # 双巨型优雅凶悍弧形羊角（平滑上卷尖锋！）
    for sgn in (-1, 1):
        horn_pts = []
        for i in range(18):
            u = i / 17.0
            hx = 0.50 + sgn * (0.14 + 0.27 * math.sin(u * math.pi * 0.68) - 0.06 * (u ** 2.4))
            hy = 0.37 - 0.26 * (u ** 1.15) - 0.04 * math.sin(u * math.pi)
            horn_pts.append((hx, hy))
        c.stroke_polyline(horn_pts, 23.0, INK, wobble=2.4, taper=True)
        c.stroke_polyline(horn_pts[2:-2], 10.0, RED_INK, wobble=1.6, taper=True)
    # 顶部三尖哥特铁棘王冠
    c.stroke_polyline(
        [(0.34, 0.34), (0.37, 0.16), (0.44, 0.28), (0.50, 0.09), (0.56, 0.28), (0.63, 0.16), (0.66, 0.34)],
        16.0, INK, wobble=2.0, taper=True,
    )
    # 暗黑颅骨额头墨影填充 + 粗犷铁面具外廓
    c.fill_blob(
        [(0.50, 0.29), (0.69, 0.39), (0.71, 0.52), (0.50, 0.45), (0.29, 0.52), (0.31, 0.39)],
        INK_SOFT, alpha_scale=0.35, rough=2.5,
    )
    c.stroke_polyline(
        [(0.50, 0.28), (0.70, 0.38), (0.72, 0.55), (0.62, 0.78), (0.50, 0.90),
         (0.38, 0.78), (0.28, 0.55), (0.30, 0.38)],
        20.5, INK, wobble=2.6, closed=True,
    )
    c.stroke_polyline([(0.50, 0.29), (0.50, 0.89)], 11.5, INK, wobble=1.5)
    # 凶恶红黑怒目 + 熔炉面甲纵铁栅口 + 排线阴影
    for sgn in (-1, 1):
        c.fill_blob([(0.5 + sgn * 0.045, 0.49), (0.5 + sgn * 0.21, 0.41), (0.5 + sgn * 0.18, 0.54)], INK, rough=1.8)
        c.fill_blob([(0.5 + sgn * 0.075, 0.49), (0.5 + sgn * 0.175, 0.445), (0.5 + sgn * 0.15, 0.52)], RED_INK, rough=1.0)
        c.stroke_polyline([(0.5 + sgn * 0.22, 0.56), (0.5 + sgn * 0.15, 0.66)], 6.5, INK_SOFT, wobble=1.2)
    for tx in (0.39, 0.445, 0.555, 0.61):
        c.stroke_polyline([(tx, 0.63), (tx, 0.81)], 10.5, INK, wobble=1.3, taper=False)
    c.stroke_polyline([(0.34, 0.64), (0.66, 0.64)], 11.5, INK, wobble=1.4)
    icons.append(("icon_node_boss.png", c.render(200, OUT_DIR / "icon_node_boss.png")))

    # 10. 起点：粗黑哥特尖塔石拱门 + 内悬小孤火灯
    c = DipPenCanvas(320, seed=20)
    c.stroke_polyline([(0.24, 0.82), (0.24, 0.46), (0.34, 0.26), (0.50, 0.13), (0.66, 0.26), (0.76, 0.46), (0.76, 0.82)], 18.0, INK, wobble=2.2)
    c.stroke_polyline([(0.33, 0.82), (0.33, 0.48), (0.41, 0.34), (0.50, 0.25), (0.59, 0.34), (0.67, 0.48), (0.67, 0.82)], 9.5, INK_SOFT, wobble=1.6)
    c.stroke_polyline([(0.14, 0.82), (0.86, 0.82)], 16.5, INK, wobble=1.8)
    c.stroke_polyline([(0.50, 0.26), (0.50, 0.48)], 8.0, INK, wobble=1.0)
    c.ink_dot(0.50, 0.57, 15.0, GOLD_WASH, alpha_scale=0.88)
    c.stroke_polyline([(0.50, 0.47), (0.58, 0.57), (0.50, 0.67), (0.42, 0.57)], 9.5, INK, wobble=1.2, closed=True)
    icons.append(("icon_node_start.png", c.render(128, OUT_DIR / "icon_node_start.png")))

    # 11. 鲜红朱砂手绘毛笔落印圈（node_stamp_ring.png — 像在羊皮卷上亲手用红墨画圈标记！）
    rc = DipPenCanvas(320, seed=99)
    rc.stroke_arc(0.50, 0.50, 0.40, 0.38, -28, 352, 16.0, RED_INK, wobble=5.0, taper=True, steps=54)
    rc.stroke_arc(0.51, 0.49, 0.39, 0.37, 140, 325, 7.5, (140, 18, 22), wobble=4.2, taper=True, steps=28)
    # 几粒自然红墨飞溅微点
    rc.ink_dot(0.86, 0.26, 4.5, RED_INK, alpha_scale=0.8)
    rc.ink_dot(0.14, 0.72, 3.8, RED_INK, alpha_scale=0.7)
    rc.render(144, OUT_DIR / "node_stamp_ring.png", subtle_parchment_halo=False)

    # 12. 已踏破节点「朱砂干墨粗犷红叉」(node_cleared_mark.png — 一眼区分已走过 vs 当前所在！)
    xc = DipPenCanvas(320, seed=101)
    DRIED_RED = (148, 24, 28)
    xc.stroke_polyline([(0.20, 0.24), (0.51, 0.52), (0.82, 0.78)], 18.0, DRIED_RED, wobble=4.0, taper=True)
    xc.stroke_polyline([(0.79, 0.21), (0.48, 0.51), (0.22, 0.81)], 16.5, RED_INK, wobble=4.2, taper=True)
    xc.ink_dot(0.84, 0.24, 4.2, RED_INK, alpha_scale=0.72)
    xc.ink_dot(0.17, 0.76, 3.6, DRIED_RED, alpha_scale=0.68)
    xc.render(144, OUT_DIR / "node_cleared_mark.png", subtle_parchment_halo=False)

    # 13. 沾水羽笔手绘小图标 (quill_icon.png — 供左下「右键画路 / 拭去笔迹」纸面原生控件使用！)
    qc = DipPenCanvas(320, seed=108)
    # 优雅弧形羽毛笔杆 + 笔尖
    qc.stroke_polyline([(0.18, 0.84), (0.36, 0.65), (0.58, 0.40), (0.80, 0.16)], 14.0, INK, wobble=1.8, taper=True)
    # 羽翼轮廓与几道潇洒羽裂纹
    qc.stroke_polyline([(0.34, 0.62), (0.31, 0.42), (0.46, 0.24), (0.68, 0.14), (0.82, 0.15)], 13.0, INK, wobble=2.2, taper=True)
    qc.stroke_polyline([(0.40, 0.64), (0.60, 0.56), (0.76, 0.36), (0.82, 0.17)], 12.0, INK, wobble=2.2, taper=True)
    for px, py, qx, qy in [(0.45, 0.32, 0.39, 0.41), (0.58, 0.23, 0.51, 0.34), (0.66, 0.42, 0.55, 0.48)]:
        qc.stroke_polyline([(px, py), (qx, qy)], 7.5, INK_SOFT, wobble=1.2)
    # 笔尖一滴欲滴未滴的鲜朱砂墨珠！
    qc.ink_dot(0.16, 0.86, 13.0, RED_INK, alpha_scale=0.92)
    qc.render(96, OUT_DIR / "quill_icon.png", subtle_parchment_halo=False)

    return icons


# ═══════════════════════════════════════════════════════════════════════════
# 3. 2026 去 AI 味纸面原生控件资产：焦边羊皮便笺浮卡 + 朱砂火漆蜡印收卷章
# ═══════════════════════════════════════════════════════════════════════════
def build_parchment_tooltip_card():
    """生成 9-slice 友好、带柔和纸面投影与焦边毛边的浅暖羊皮便笺浮卡 (480x200 RGBA)。"""
    W, H = 480, 200
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx = xx / float(W - 1)
    ny = yy / float(H - 1)

    macro = fbm_noise(H, W, [28.0, 11.0], [0.62, 0.38], 1301)
    micro = fbm_noise(H, W, [3.0, 1.1], [0.55, 0.45], 1302)
    tear = (smooth_noise(H, W, 14.0, 1303) - 0.5) * 7.5 + (smooth_noise(H, W, 4.5, 1304) - 0.5) * 3.0

    # 卡片实体边界（四周留出足够空间容纳柔和投影，保证 9-slice margin=32 绝不裁剪！）
    pad_l, pad_r, pad_t, pad_b = 14.0, 18.0, 12.0, 20.0
    dl = xx - (pad_l + tear * 0.45)
    dr = (W - pad_r + tear * 0.45) - xx
    dt = yy - (pad_t + tear * 0.40)
    db = (H - pad_b + tear * 0.40) - yy
    md = np.minimum(np.minimum(dl, dr), np.minimum(dt, db))

    card_mask = np.clip((md + 1.2) / 2.6, 0.0, 1.0)

    # 漂浮投影（右下偏移 +4, +6，柔化暗褐纸影，像真正悬浮在地图卷面之上的轻盈纸笺！）
    sh_dl = (xx - 4.0) - (pad_l + tear * 0.45)
    sh_dr = (W - pad_r + tear * 0.45) - (xx - 4.0)
    sh_dt = (yy - 6.0) - (pad_t + tear * 0.40)
    sh_db = (H - pad_b + tear * 0.40) - (yy - 6.0)
    sh_md = np.minimum(np.minimum(sh_dl, sh_dr), np.minimum(sh_dt, sh_db))
    sh_raw = np.clip((sh_md + 2.0) / 3.0, 0.0, 1.0)
    shadow_a = gaussian_filter(sh_raw, sigma=7.5) * 0.44 * (1.0 - card_mask)

    # 浅亮暖羊皮纸面（比古卷略提亮一档，形成自然纸张叠放层次！）
    edge_toast = np.exp(-np.maximum(0.0, md) / 14.0) * card_mask
    edge_char = np.exp(-np.maximum(0.0, md) / 4.2) * card_mask

    r = 0.945 - edge_toast * 0.095 - edge_char * 0.24 + (macro - 0.5) * 0.055 + (micro - 0.5) * 0.025
    g = 0.892 - edge_toast * 0.115 - edge_char * 0.27 + (macro - 0.5) * 0.052 + (micro - 0.5) * 0.024
    b = 0.778 - edge_toast * 0.145 - edge_char * 0.30 + (macro - 0.5) * 0.048 + (micro - 0.5) * 0.020

    # 内侧手绘极细铁胆墨线框 + 左边缘一抹克制暗红朱砂书脊标记
    inner_line = np.exp(-((md - 8.0) / 1.15) ** 2) * card_mask * 0.44 * (0.70 + 0.30 * micro)
    r = r * (1.0 - inner_line) + 0.17 * inner_line
    g = g * (1.0 - inner_line) + 0.11 * inner_line
    b = b * (1.0 - inner_line) + 0.07 * inner_line

    # 合成投影 + 纸卡
    out_a = np.clip(card_mask + shadow_a, 0.0, 1.0)
    safe_a = np.maximum(out_a, 1e-6)
    sh_rgb = np.array([0.07, 0.04, 0.025], dtype=np.float32)
    out_r = (np.clip(r, 0, 1) * card_mask + sh_rgb[0] * shadow_a) / safe_a
    out_g = (np.clip(g, 0, 1) * card_mask + sh_rgb[1] * shadow_a) / safe_a
    out_b = (np.clip(b, 0, 1) * card_mask + sh_rgb[2] * shadow_a) / safe_a

    rgba = np.stack([out_r, out_g, out_b, out_a], axis=2)
    Image.fromarray((np.clip(rgba, 0, 1) * 255.0).astype(np.uint8), mode="RGBA").save(
        OUT_DIR / "parchment_tooltip_card.png"
    )
    print("Saved parchment_tooltip_card.png")


def build_wax_seal_buttons():
    """生成 2 态手工熔蜡朱砂火漆印章（正常态 + 烛光提亮悬停态，彻底消灭右下黑方框按钮！）。"""
    S = 192
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    cx, cy = S * 0.5, S * 0.5
    dx = xx - cx
    dy = yy - cy
    r = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)

    # 有机熔化火漆外廓（多阶低频谐波模拟蜡液自然流淌凸耳）
    blob_r = (
        70.0
        + 5.2 * np.sin(ang * 3.0 + 0.6)
        + 3.6 * np.cos(ang * 5.0 - 1.1)
        + 2.4 * np.sin(ang * 7.0 + 2.2)
        + 2.2 * np.exp(-((ang - 1.15) / 0.35) ** 2) * 3.2  # 右下角一滴小蜡垂
    )
    wax_mask = np.clip((blob_r - r) / 2.6, 0.0, 1.0)

    # 底部柔和压纸投影
    sh_r = np.hypot(dx - 4.0, dy - 6.0)
    sh_ang = np.arctan2(dy - 6.0, dx - 4.0)
    sh_blob = (
        70.0
        + 5.2 * np.sin(sh_ang * 3.0 + 0.6)
        + 3.6 * np.cos(sh_ang * 5.0 - 1.1)
        + 2.4 * np.sin(sh_ang * 7.0 + 2.2)
        + 2.2 * np.exp(-((sh_ang - 1.15) / 0.35) ** 2) * 3.2
    )
    sh_raw = np.clip((sh_blob - sh_r) / 3.0, 0.0, 1.0)
    shadow_a = gaussian_filter(sh_raw, sigma=6.5) * 0.46 * (1.0 - wax_mask)

    # 火漆表面立体高度场：外圈鼓起厚蜡唇 + 中央下凹压印池 + 精细哥特十字余烬浮雕
    wax_grain = smooth_noise(S, S, 3.0, 1401)
    rim_profile = np.exp(-((r - (blob_r - 12.0)) / 10.5) ** 2) * 1.05
    bowl = np.clip((52.0 - r) / 8.0, 0.0, 1.0) * (-0.42)
    inner_ring = np.exp(-((r - 45.0) / 2.8) ** 2) * 0.58

    # 中央浮雕：优雅哥特尖十字 + 中心菱芒（象征余烬封卷印！）
    ax, ay = np.abs(dx), np.abs(dy)
    cross_v = np.clip(1.0 - ax / (6.0 - np.clip(ay / 30.0, 0, 1) * 2.2), 0, 1) * np.clip((31.0 - ay) / 3.0, 0, 1)
    cross_h = np.clip(1.0 - ay / (5.8 - np.clip(ax / 24.0, 0, 1) * 2.0), 0, 1) * np.clip((23.0 - ax) / 3.0, 0, 1)
    center_dia = np.clip(1.0 - (ax + ay) / 13.5, 0, 1)
    # 十字四端小菱钉
    end_dots = (
        np.exp(-((dx) ** 2 + (dy + 31.0) ** 2) / 16.0)
        + np.exp(-((dx) ** 2 + (dy - 31.0) ** 2) / 16.0)
        + np.exp(-((dx + 23.0) ** 2 + (dy) ** 2) / 15.0)
        + np.exp(-((dx - 23.0) ** 2 + (dy) ** 2) / 15.0)
    )
    emblem = np.clip(np.maximum(np.maximum(cross_v, cross_h), center_dia) + end_dots * 0.75, 0, 1) * 0.72

    height = (rim_profile + bowl + inner_ring + emblem + (wax_grain - 0.5) * 0.08) * wax_mask
    height = gaussian_filter(height, sigma=1.1)

    # 左上烛光方向求法线明暗 + 半哑光蜡质高光
    gy, gx = np.gradient(height)
    lx, ly, lz = -0.58, -0.64, 0.50
    nx_n, ny_n, nz_n = -gx * 2.2, -gy * 2.2, np.ones_like(height) * 0.55
    nlen = np.sqrt(nx_n ** 2 + ny_n ** 2 + nz_n ** 2) + 1e-6
    nx_n, ny_n, nz_n = nx_n / nlen, ny_n / nlen, nz_n / nlen
    ndotl = np.clip(nx_n * lx + ny_n * ly + nz_n * lz, 0.0, 1.0)
    # 半程向量柔和蜡面高光
    hx, hy, hz = lx, ly, lz + 1.0
    hlen = math.sqrt(hx * hx + hy * hy + hz * hz)
    spec = np.power(np.clip((nx_n * hx + ny_n * hy + nz_n * hz) / hlen, 0.0, 1.0), 14.0) * 0.34

    for fname, boost in [("wax_seal_close.png", 1.0), ("wax_seal_close_hover.png", 1.18)]:
        shade = (0.44 + 0.72 * ndotl) * boost
        # 深邃典雅朱砂暗红蜡色（非荧光塑料红！）
        wr = np.clip(0.64 * shade + spec * 0.92 + emblem * 0.08 * boost, 0.0, 1.0)
        wg = np.clip(0.12 * shade + spec * 0.42 + emblem * 0.03 * boost, 0.0, 1.0)
        wb = np.clip(0.11 * shade + spec * 0.32, 0.0, 1.0)
        # 凹槽边缘微暗沉积
        ao = 1.0 - np.clip((49.0 - r) / 5.0, 0, 1) * np.clip((r - 41.0) / 5.0, 0, 1) * 0.25
        wr *= ao
        wg *= ao
        wb *= ao

        out_a = np.clip(wax_mask + shadow_a, 0.0, 1.0)
        safe_a = np.maximum(out_a, 1e-6)
        sh_c = (0.09, 0.04, 0.025)
        fr = (wr * wax_mask + sh_c[0] * shadow_a) / safe_a
        fg = (wg * wax_mask + sh_c[1] * shadow_a) / safe_a
        fb = (wb * wax_mask + sh_c[2] * shadow_a) / safe_a
        rgba = np.stack([fr, fg, fb, out_a], axis=2)
        Image.fromarray((np.clip(rgba, 0, 1) * 255.0).astype(np.uint8), mode="RGBA").save(OUT_DIR / fname)
        print(f"Saved {fname}")


def build_contact_preview(bg_img: Image.Image, icons):
    sheet = bg_img.resize((1280, 720), Image.Resampling.LANCZOS).convert("RGBA")
    for i, (name, im) in enumerate(icons):
        col = i % 5
        row = i // 5
        cx = 165 + col * 238
        cy = 210 + row * 280
        thumb = im.resize((116, 116), Image.Resampling.LANCZOS)
        sheet.paste(thumb, (cx - 58, cy - 58), thumb)
    out = SCRATCH_DIR / "starmap_parchment_v3_contact.png"
    sheet.convert("RGB").save(out)
    print(f"Saved parchment v3 contact preview -> {out}")


if __name__ == "__main__":
    bg = build_parchment_pandemonium_scroll()
    icons = build_all_ink_doodle_icons()
    build_parchment_tooltip_card()
    build_wax_seal_buttons()
    build_contact_preview(bg, icons)
