"""
EmberDown Act I 关底首领「守棺苦行王 (Coffin King)」厚涂 32-bit 像素定妆工坊 v2（殿堂级重构）
彻底修正 v1 偏浅/偏对称/火纹碎点痛点：
  1. 极沉郁厚涂色阶：黑铁重甲压沉至油润深炭铁，古青铜转为深黑褐铜 + 氧化深青铜绿，
     克系血肉转为焦黑凝血暗红（70% 深暗厚重，只在立体棱脊挑冷银/古金高光 + 暗红薪火底反光）；
  2. 真正的《黑魂 3》薪王柴薪闷烧火焰条纹（Domain-Warped Flow Ember Veins）：
     细长连续、沿甲片/血肉肌理蜿蜒若隐若现的暗红焦橙炭丝，彻底告别碎红点；
  3. 3/4 侧身威严倒三角 P1 守棺苦行王（修长哥特裂纹高冠面盔 + 千年黑青铜巨棺 + 90px 残破十字墓碑巨剑）；
  4. 非对称畸变恐怖 P2 破棺秽渊（保留弓背爆甲轮廓 + 撕裂焦黑血肉 + 参差外翻惨白巨骨肋 +
     3 条狂乱盘曲带骨刺深渊巨触须 + 残碎面盔下错落炽金血瞳 + 撕裂胸炮炉口）；
  5. 哥特雕塑级「悬浮十字青铜棺」与「西撒同款天降永眠墓碑」。
"""

from __future__ import annotations

import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
ROAD_PATH = ROOT / "Assets" / "Sprites" / "Environment" / "Cemetery" / "road_25d_tile.png"
ASH_PATH = ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle8.png"
BELL_PATH = ROOT / "Assets" / "Sprites" / "Enemies" / "bell_penitent_idle8.png"
REAPER_PATH = ROOT / "Assets" / "Sprites" / "Enemies" / "reaper_skel_idle8.png"

OUT_CACHE = ROOT / "Tools" / "raw_cache" / "boss_coffin_king_concept"
ARTIFACT_DIR = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\d8f6c191-88f5-47b1-a117-b36ffb51027e\bestiary_media")
OUT_CACHE.mkdir(parents=True, exist_ok=True)
ARTIFACT_DIR.mkdir(parents=True, exist_ok=True)

OUTLINE = np.array([9, 7, 14, 255], dtype=np.uint8)

# =============================================================================
# 1. 极度厚重沉郁的 7 阶厚涂主色板（与 Ash / 血墓剑骸 / 吊钟苦刑徒 100% 同调！）
# =============================================================================
# 油润深炭黑铁（暗部深沉如玄铁，高光仅在锐利棱脊冷银挑亮）
PAL_IRON = np.array([
    [13, 11, 20],
    [21, 19, 31],
    [32, 30, 45],
    [47, 46, 64],
    [68, 69, 90],
    [100, 103, 126],
    [148, 152, 176],
], dtype=np.float32)

# 千年深黑古青铜（厚重古铜褐黑 -> 沉古铜 -> 暗金棱角 + 古墓深氧化青绿）
PAL_BRONZE = np.array([
    [15, 11, 12],
    [28, 20, 17],
    [45, 32, 24],
    [68, 48, 32],
    [96, 68, 41],
    [132, 96, 54],
    [172, 134, 78],
], dtype=np.float32)
VERDIGRIS_DARK = np.array([22, 42, 40], dtype=np.float32)
VERDIGRIS_MID  = np.array([38, 68, 62], dtype=np.float32)

# 焦黑凝血克系暗肉（80% 压在深焦黑紫红，只靠湿润暗红筋膜挑厚涂体积！）
PAL_FLESH = np.array([
    [14, 6, 12],
    [24, 8, 15],
    [40, 11, 19],
    [60, 15, 24],
    [84, 21, 30],
    [114, 31, 38],
    [148, 48, 48],
], dtype=np.float32)

# 沧桑烟熏古骨（冷灰根部 -> 旧象牙 -> 锋锐惨白骨尖，厚重不发白塑料！）
PAL_BONE = np.array([
    [34, 28, 36],
    [62, 54, 62],
    [98, 90, 92],
    [140, 132, 126],
    [182, 174, 162],
    [216, 208, 192],
    [240, 234, 218],
], dtype=np.float32)

# 沉郁血渍苦修暗红布袍
PAL_CLOTH = np.array([
    [20, 6, 11],
    [36, 9, 16],
    [58, 13, 21],
    [86, 18, 27],
    [118, 26, 34],
    [154, 40, 42],
], dtype=np.float32)

EMBER_HALO   = np.array([76, 14, 16], dtype=np.float32)
EMBER_DEEP   = np.array([138, 22, 24, 255], dtype=np.uint8)
EMBER_RED    = np.array([204, 46, 30, 255], dtype=np.uint8)
EMBER_ORANGE = np.array([242, 118, 34, 255], dtype=np.uint8)
EMBER_GOLD   = np.array([255, 204, 88, 255], dtype=np.uint8)
EMBER_WHITE  = np.array([255, 244, 206, 255], dtype=np.uint8)


# =============================================================================
# 2. 厚涂体积着色器 & 真正的「黑魂薪王」流场柴薪火纹引擎
# =============================================================================
def make_value_noise(h: int, w: int, scale: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    gh = max(2, int(h / scale) + 2)
    gw = max(2, int(w / scale) + 2)
    grid = rng.random((gh, gw), dtype=np.float32)
    yy = np.linspace(0, gh - 2, h)
    xx = np.linspace(0, gw - 2, w)
    yi = yy.astype(np.int32)
    xi = xx.astype(np.int32)
    yf = (yy - yi)[:, None]
    xf = (xx - xi)[None, :]
    yf = yf * yf * (3 - 2 * yf)
    xf = xf * xf * (3 - 2 * xf)
    v00 = grid[yi[:, None], xi[None, :]]
    v10 = grid[yi[:, None], xi[None, :] + 1]
    v01 = grid[yi[:, None] + 1, xi[None, :]]
    v11 = grid[yi[:, None] + 1, xi[None, :] + 1]
    return (v00 * (1 - xf) + v10 * xf) * (1 - yf) + (v01 * (1 - xf) + v11 * xf) * yf


def sample_bezier(ctrl_pts: list[tuple[float, float]], steps: int = 32) -> list[tuple[float, float]]:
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


def shade_impasto(
    canvas_arr: np.ndarray,
    mask: np.ndarray,
    palette: np.ndarray,
    *,
    base_value: float = 0.34,
    light_dir: tuple[float, float] = (-0.62, -0.78),
    bounce_color: np.ndarray | None = None,
    bounce_strength: float = 0.28,
    grain_strength: float = 0.16,
    edge_bevel: float = 0.30,
    seed: int = 11,
    patina_verdigris: float = 0.0,
    cinder_veins: float = 0.0,
    cinder_angle_deg: float = 28.0,
    cinder_origin: tuple[float, float] | None = None,
    outline: bool = True,
):
    """
    重度厚涂 32-bit 着色器 v2：
    - 默认 base_value=0.34，大幅压暗整体明度，让重铁、古青铜与暗血肉极度厚重沉郁；
    - 仅在左上冷月受光脊线与局部坡度倒角挑出冷银/古金高光，塑造油画厚涂雕像立体感；
    - cinder_veins：采用方向流场扭曲正弦脊线（Domain-Warped Ember Veins），
      织出连贯弯曲、若隐若现的【黑魂薪王柴薪火焰条纹】，彻底杜绝随机红麻子点！
    """
    ys, xs = np.where(mask)
    if len(xs) == 0:
        return

    y0, y1 = int(ys.min()), int(ys.max())
    x0, x1 = int(xs.min()), int(xs.max())
    sub_h = max(1, y1 - y0 + 1)
    sub_w = max(1, x1 - x0 + 1)
    sub_m = mask[y0:y1 + 1, x0:x1 + 1]

    cy = (y0 + y1) * 0.5
    cx = (x0 + x1) * 0.5
    ry = max(2.2, sub_h * 0.52)
    rx = max(2.2, sub_w * 0.52)

    m_pad = np.pad(sub_m, 1, mode="constant", constant_values=False)
    e1 = sub_m & m_pad[:-2, 1:-1] & m_pad[2:, 1:-1] & m_pad[1:-1, :-2] & m_pad[1:-1, 2:]
    e1_pad = np.pad(e1, 1, mode="constant", constant_values=False)
    e2 = e1 & e1_pad[:-2, 1:-1] & e1_pad[2:, 1:-1] & e1_pad[1:-1, :-2] & e1_pad[1:-1, 2:]
    inner_rim = sub_m & (~e1)
    sub_rim = e1 & (~e2)

    n_broad = make_value_noise(sub_h, sub_w, 6.5, seed)
    n_fine = make_value_noise(sub_h, sub_w, 2.2, seed + 37)
    grain = (n_broad * 0.70 + n_fine * 0.30) - 0.5

    yy, xx = np.mgrid[y0:y1 + 1, x0:x1 + 1]
    nx = (xx - cx) / rx
    ny = (yy - cy) / ry
    nz = np.sqrt(np.clip(1.0 - 0.60 * (nx * nx + ny * ny), 0.12, 1.0))

    lx, ly = light_dir
    ndotl = nx * lx + ny * ly
    t = np.clip(base_value + ndotl * 0.42 + nz * 0.14 + grain * grain_strength, 0.0, 1.0)

    # 锐利厚涂边棱高光 & 背光深沉暗面
    t = np.where(inner_rim & (ndotl > 0.18), np.clip(t + edge_bevel, 0.0, 1.0), t)
    t = np.where(sub_rim & (ndotl > 0.34), np.clip(t + edge_bevel * 0.52, 0.0, 1.0), t)
    t = np.where(inner_rim & (ndotl < -0.15), np.clip(t - 0.24, 0.0, 1.0), t)

    n_cols = len(palette)
    bayer = np.array([[0.0, 0.5], [0.75, 0.25]], dtype=np.float32)
    b_pat = bayer[yy % 2, xx % 2] - 0.375
    idx = np.clip(np.round(t * (n_cols - 1) + b_pat * 0.22), 0, n_cols - 1).astype(np.int32)
    rgb = palette[idx].copy()

    # 下沿与暗部吃进沉郁暗红薪火环境反光
    if bounce_color is not None and bounce_strength > 0:
        b_fac = np.clip((nx * 0.35 + ny * 0.85) * 0.65 + 0.15, 0.0, 1.0) * (1.0 - t * 0.78) * bounce_strength
        rgb = rgb * (1.0 - b_fac[:, :, None]) + bounce_color[None, None, :] * b_fac[:, :, None]

    # 千年氧化深青铜绿（集中在凹处与暗部，绝不发灰脏！）
    if patina_verdigris > 0.0:
        p_n = make_value_noise(sub_h, sub_w, 5.8, seed + 83)
        p_d = (p_n > (1.0 - patina_verdigris)) & (t < 0.52)
        p_m = (p_n > (1.0 - patina_verdigris * 0.42)) & (t < 0.44)
        rgb[p_d] = rgb[p_d] * 0.45 + VERDIGRIS_DARK * 0.55
        rgb[p_m] = rgb[p_m] * 0.35 + VERDIGRIS_MID * 0.65

    # ★ 真正的「黑魂薪王」柴薪闷烧火焰条纹（连贯、流动、若隐若现！）★
    if cinder_veins > 0.0:
        ang = math.radians(cinder_angle_deg)
        u_dir = (xx - cx) * math.cos(ang) + (yy - cy) * math.sin(ang)
        v_dir = -(xx - cx) * math.sin(ang) + (yy - cy) * math.cos(ang)
        warp = make_value_noise(sub_h, sub_w, 9.0, seed + 141) * 14.0
        warp2 = make_value_noise(sub_h, sub_w, 4.5, seed + 193) * 4.5
        # 连续弯曲炭裂火纹场（间距约 10~13px，呈自然纵斜向薪柴灼痕！）
        band = np.abs(np.sin((u_dir + warp + warp2) * 0.27))
        # 调光掩码让火纹沿着条纹自然明灭（若隐若现，不是全条死亮！）
        flicker = make_value_noise(sub_h, sub_w, 6.2, seed + 251)

        if cinder_origin is not None:
            ox, oy = cinder_origin
            ed = np.hypot((xx - ox) / max(14.0, rx * 1.45), (yy - oy) / max(14.0, ry * 1.45))
            prox = np.clip(1.22 - ed * 0.62, 0.25, 1.18)
        else:
            prox = np.ones((sub_h, sub_w), dtype=np.float32)

        vis = (flicker * prox) * cinder_veins
        # 条纹只浮现在中暗部，留出亮棱冷铁质感形成高级冷暖反差（强化连贯薪王柴薪条纹可读性！）
        dark_ok = (t < 0.68) & e1
        v_halo = dark_ok & (band < 0.28) & (vis > 0.30)
        v_deep = dark_ok & (band < 0.16) & (vis > 0.38)
        v_org  = dark_ok & (band < 0.082) & (vis > 0.56)
        v_gold = dark_ok & (band < 0.036) & (vis > 0.78)

        rgb[v_halo] = rgb[v_halo] * 0.58 + EMBER_HALO * 0.42
        rgb[v_deep] = rgb[v_deep] * 0.25 + EMBER_DEEP[:3].astype(np.float32) * 0.75
        rgb[v_org]  = EMBER_ORANGE[:3].astype(np.float32)
        rgb[v_gold] = EMBER_GOLD[:3].astype(np.float32)

    out_region = canvas_arr[y0:y1 + 1, x0:x1 + 1]
    out_region[sub_m, :3] = np.clip(rgb[sub_m], 0, 255).astype(np.uint8)
    out_region[sub_m, 3] = 255
    canvas_arr[y0:y1 + 1, x0:x1 + 1] = out_region

    if outline:
        dil = mask.copy()
        dil[1:, :] |= mask[:-1, :]
        dil[:-1, :] |= mask[1:, :]
        dil[:, 1:] |= mask[:, :-1]
        dil[:, :-1] |= mask[:, 1:]
        edge = dil & (~mask) & (canvas_arr[:, :, 3] < 200)
        canvas_arr[edge] = OUTLINE


def poly_mask(h: int, w: int, pts: list[tuple[float, float]]) -> np.ndarray:
    im = Image.new("L", (w, h), 0)
    ImageDraw.Draw(im).polygon([(round(x), round(y)) for x, y in pts], fill=255)
    return np.array(im) > 128


def capsule_mask(h: int, w: int, p0, p1, r0: float, r1: float) -> np.ndarray:
    im = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(im)
    steps = max(12, int(math.hypot(p1[0] - p0[0], p1[1] - p0[1]) * 2.2))
    for i in range(steps + 1):
        t = i / float(steps)
        x = p0[0] + (p1[0] - p0[0]) * t
        y = p0[1] + (p1[1] - p0[1]) * t
        r = r0 + (r1 - r0) * t
        d.ellipse([(x - r, y - r), (x + r, y + r)], fill=255)
    return np.array(im) > 128


def ribbon_mask(h: int, w: int, ctrl_pts: list[tuple[float, float]], r_start: float, r_end: float) -> np.ndarray:
    pts = sample_bezier(ctrl_pts, 38)
    im = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(im)
    n = len(pts) - 1
    for i in range(n + 1):
        u = i / float(max(1, n))
        r = r_start * (1.0 - u) + r_end * u
        x, y = pts[i]
        d.ellipse([(x - r, y - r), (x + r, y + r)], fill=255)
    return np.array(im) > 128


def draw_impasto_chain(arr: np.ndarray, ctrl_pts: list[tuple[float, float]], link_step: float = 4.6):
    im = Image.fromarray(arr, "RGBA")
    d = ImageDraw.Draw(im)
    pts = sample_bezier(ctrl_pts, 28)
    acc = 0.0
    toggle = 0
    for i in range(len(pts) - 1):
        x0, y0 = pts[i]
        x1, y1 = pts[i + 1]
        acc += math.hypot(x1 - x0, y1 - y0)
        if acc >= link_step or i == 0:
            acc = 0.0
            mx, my = (x0 + x1) * 0.5, (y0 + y1) * 0.5
            r = 2.5 if toggle % 2 == 0 else 1.9
            d.ellipse([(mx - r - 1, my - r - 1), (mx + r + 1, my + r + 1)], fill=tuple(OUTLINE))
            c = (84, 86, 108, 255) if toggle % 2 == 0 else (38, 36, 52, 255)
            d.ellipse([(mx - r, my - r), (mx + r, my + r)], fill=c)
            if toggle % 2 == 0:
                d.point((int(round(mx - 1)), int(round(my - 1))), fill=(148, 152, 176, 255))
                d.point((int(round(mx)), int(round(my))), fill=tuple(OUTLINE))
            toggle += 1
    arr[:] = np.array(im)


def draw_gold_blood_eye(arr: np.ndarray, cx: float, cy: float, rx: float, ry: float, glow_ring: bool = True):
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    dx = (xx - cx) / max(1.0, rx)
    dy = (yy - cy) / max(1.0, ry)
    almond = dx * dx + (dy / np.clip(1.05 - 0.55 * np.abs(dx), 0.15, 1.05)) ** 2
    if glow_ring:
        arr[(almond >= 1.0) & (almond <= 1.85)] = [56, 10, 18, 255]
    arr[almond <= 1.18] = OUTLINE
    arr[almond <= 0.88] = [132, 18, 26, 255]
    arr[almond <= 0.62] = [226, 78, 26, 255]
    arr[almond <= 0.38] = [255, 206, 86, 255]
    slit = (np.abs(xx - cx) <= max(0.65, rx * 0.14)) & (np.abs(yy - cy) <= ry * 0.72) & (almond <= 0.82)
    arr[slit] = OUTLINE
    gx, gy = int(round(cx - rx * 0.28)), int(round(cy - ry * 0.22))
    if 0 <= gx < w and 0 <= gy < h:
        arr[gy, gx] = EMBER_WHITE


def finalize_dark_outline(arr: np.ndarray) -> Image.Image:
    a = arr[:, :, 3] > 160
    r = arr[:, :, 0].astype(np.int32)
    g = arr[:, :, 1].astype(np.int32)
    b = arr[:, :, 2].astype(np.int32)
    glow = ((r > 215) & (g > 125)) | ((r > 235) & (g > 230) & (b > 190))
    solid = a & (~glow)
    dil = solid.copy()
    dil[1:, :] |= solid[:-1, :]
    dil[:-1, :] |= solid[1:, :]
    dil[:, 1:] |= solid[:, :-1]
    dil[:, :-1] |= solid[:, 1:]
    out = arr.copy()
    out[dil & (arr[:, :, 3] <= 30)] = OUTLINE
    return Image.fromarray(out, "RGBA")


# =============================================================================
# 3. 定妆 ①：P1「守棺苦行王」（3/4 侧身威严修长薪王重铠 + 千年黑青铜古棺 + 90px 十字墓碑巨剑！）
# =============================================================================
def paint_p1_coffin_king() -> Image.Image:
    W, H = 172, 148
    FLOOR = 136
    arr = np.zeros((H, W, 4), dtype=np.uint8)
    bounce = np.array([98, 20, 20], dtype=np.float32)

    # 1. 背后高耸斜负的【千年黑青铜巨棺】（深沉黑褐青铜 + 氧化深绿锈斑 + 棺缝闷烧薪火！）
    cof_out = [(30, 32), (50, 12), (72, 18), (84, 52), (62, 108), (38, 102), (24, 64)]
    cof_in  = [(37, 36), (52, 20), (66, 25), (76, 54), (58, 98), (43, 94), (32, 64)]
    shade_impasto(arr, poly_mask(H, W, cof_out), PAL_BRONZE, base_value=0.30, patina_verdigris=0.45,
                  cinder_veins=0.55, cinder_angle_deg=22, cinder_origin=(56, 62), bounce_color=bounce, seed=101)
    shade_impasto(arr, poly_mask(H, W, cof_in), PAL_BRONZE * 0.86, base_value=0.26, patina_verdigris=0.55,
                  cinder_veins=0.65, cinder_angle_deg=22, cinder_origin=(56, 62), bounce_color=bounce, seed=108)

    im_t = Image.fromarray(arr, "RGBA")
    d = ImageDraw.Draw(im_t)
    # 棺身浮雕圣十字与深红渗火竖缝
    d.line([(54, 22), (52, 94)], fill=tuple(OUTLINE), width=3)
    d.line([(54, 22), (52, 94)], fill=(176, 46, 28, 255), width=1)
    d.line([(36, 48), (70, 56)], fill=tuple(OUTLINE), width=3)
    d.line([(36, 48), (70, 56)], fill=(132, 96, 54, 255), width=1)
    for px, py in [(54, 34), (53, 52), (52, 74)]:
        d.point((px, py), fill=tuple(EMBER_ORANGE))
    arr[:] = np.array(im_t)
    draw_impasto_chain(arr, [(29, 44), (52, 48), (78, 52)], link_step=4.5)
    draw_impasto_chain(arr, [(30, 78), (52, 82), (68, 86)], link_step=4.5)

    # 2. 垂地撕裂暗血红苦修长披风（厚重压暗褶皱，自带油画垂坠感）
    cloak = [(58, 48), (38, 68), (22, 108), (12, 132), (28, 126), (38, 134), (54, 126), (66, 134), (78, 114), (82, 54)]
    shade_impasto(arr, poly_mask(H, W, cloak), PAL_CLOTH, base_value=0.32, cinder_veins=0.42,
                  cinder_angle_deg=18, cinder_origin=(72, 76), bounce_color=bounce, grain_strength=0.20, seed=115)

    # 3. 3/4 侧身健硕修长的重铁长腿（前脚跨稳、后脚微蹬，威严剑圣体态，绝不方桶！）
    # 后腿（左深侧）
    bt = capsule_mask(H, W, (68, 86), (56, 108), 6.8, 5.6)
    bs = capsule_mask(H, W, (56, 108), (52, 131), 5.8, 4.8)
    bf = poly_mask(H, W, [(44, 128), (59, 127), (68, 135), (65, FLOOR), (42, FLOOR)])
    shade_impasto(arr, bt | bs | bf, PAL_IRON * 0.80, base_value=0.26, cinder_veins=0.65,
                  cinder_angle_deg=15, cinder_origin=(76, 74), bounce_color=bounce, seed=121)

    # 前腿（右前踏步，多层尖锐重铁膝甲与护胫！）
    ft = capsule_mask(H, W, (84, 86), (94, 107), 7.2, 5.8)
    fs = capsule_mask(H, W, (94, 107), (96, 131), 6.2, 5.0)
    ff = poly_mask(H, W, [(87, 128), (103, 127), (114, 135), (111, FLOOR), (86, FLOOR)])
    shade_impasto(arr, ft | fs | ff, PAL_IRON, base_value=0.33, cinder_veins=0.95,
                  cinder_angle_deg=18, cinder_origin=(82, 74), bounce_color=bounce, seed=125)
    # 锋利前膝铁甲罩 + 小腿冷铁反光脊
    f_knee = poly_mask(H, W, [(86, 100), (98, 99), (103, 108), (95, 116), (86, 110)])
    shade_impasto(arr, f_knee, PAL_IRON, base_value=0.38, edge_bevel=0.40, cinder_veins=0.55, seed=128)

    # 4. 收腰重铁裙甲 (Tassets) + 前垂残破血红教袍摆
    tabard = [(66, 82), (90, 82), (95, 118), (85, 112), (79, 124), (71, 114), (62, 121)]
    shade_impasto(arr, poly_mask(H, W, tabard), PAL_CLOTH, base_value=0.34, cinder_veins=0.48,
                  cinder_angle_deg=12, cinder_origin=(80, 84), bounce_color=bounce, seed=132)
    for tas, sd in [
        ([(58, 80), (72, 82), (70, 99), (54, 96)], 135),
        ([(84, 82), (98, 80), (102, 97), (86, 99)], 136),
    ]:
        shade_impasto(arr, poly_mask(H, W, tas), PAL_IRON, base_value=0.32, edge_bevel=0.36,
                      cinder_veins=0.80, cinder_origin=(80, 74), seed=sd)

    # 5. 倒三角宽肩收腰的【薪王焦炭黑铁胸甲】（浑身柴薪闷烧细密流动火焰条纹！）
    chest = [(58, 46), (100, 48), (97, 68), (88, 84), (66, 84), (58, 66)]
    shade_impasto(arr, poly_mask(H, W, chest), PAL_IRON, base_value=0.31, edge_bevel=0.34,
                  cinder_veins=1.28, cinder_angle_deg=32, cinder_origin=(80, 64),
                  bounce_color=bounce, seed=140)
    # 胸铠深处窄长紧锁的薪火炉缝（克制高冷，绝不变成呆萌大烤箱！）
    im_t = Image.fromarray(arr, "RGBA")
    d = ImageDraw.Draw(im_t)
    d.polygon([(74, 56), (86, 56), (83, 74), (77, 74)], fill=tuple(OUTLINE))
    d.polygon([(76, 58), (84, 58), (82, 72), (78, 72)], fill=(166, 30, 26, 255))
    d.line([(80, 59), (80, 71)], fill=(255, 198, 84, 255), width=2)
    for ybar in (61, 65, 69):
        d.line([(74, ybar), (85, ybar)], fill=tuple(OUTLINE), width=1)
    arr[:] = np.array(im_t)

    # 古青铜缠链腰带 + 斜跨束棺铁链
    shade_impasto(arr, poly_mask(H, W, [(63, 79), (92, 79), (91, 86), (64, 86)]),
                  PAL_BRONZE, base_value=0.34, patina_verdigris=0.35, seed=145)
    draw_impasto_chain(arr, [(60, 54), (78, 78), (94, 56)], link_step=4.4)

    # 6. 极度修长冷峻的【哥特尖顶苦行高冠面盔】（彻底抛弃圆海胆头！对标黑魂薪王化身！）
    # 暗红褶皱高领布巾
    shade_impasto(arr, poly_mask(H, W, [(64, 42), (96, 44), (99, 53), (60, 52)]),
                  PAL_CLOTH, base_value=0.30, cinder_veins=0.40, seed=150)
    # 修长斜削的哥特骑士尖顶重面盔（略微前倾俯视玩家，傲慢又悲壮！）
    helm = [(68, 45), (67, 29), (73, 15), (79, 8), (85, 16), (92, 30), (90, 44), (82, 49), (73, 48)]
    shade_impasto(arr, poly_mask(H, W, helm), PAL_IRON, base_value=0.33, edge_bevel=0.42,
                  cinder_veins=0.88, cinder_angle_deg=24, cinder_origin=(82, 36), bounce_color=bounce, seed=155)
    # 额周不对称折断的【苦行黑铁荆棘残冠】（贴合盔顶斜掠，高级不搞笑！）
    for sp in [
        [(67, 26), (59, 17), (70, 21)],
        [(71, 18), (68, 9), (75, 16)],
        [(84, 17), (91, 9), (87, 22)],
        [(90, 27), (98, 21), (90, 32)],
    ]:
        shade_impasto(arr, poly_mask(H, W, sp), PAL_IRON, base_value=0.34, edge_bevel=0.38, seed=158)
    # 面甲狭长黑暗十字槽 + 两道冷冽灼热炽金血瞳！
    im_t = Image.fromarray(arr, "RGBA")
    d = ImageDraw.Draw(im_t)
    d.line([(81, 18), (81, 46)], fill=tuple(OUTLINE), width=2)
    d.polygon([(72, 30), (89, 31), (87, 35), (73, 34)], fill=tuple(OUTLINE))
    arr[:] = np.array(im_t)
    draw_gold_blood_eye(arr, 77.0, 32.5, 2.2, 1.3, glow_ring=False)
    draw_gold_blood_eye(arr, 85.0, 33.0, 2.1, 1.3, glow_ring=False)

    # 7. 后侧右臂 + 史诗神兵【92px 残破黑铁青铜十字墓碑巨剑】（沉重斜拄地面，威慑感封神！）
    r_arm = capsule_mask(H, W, (96, 54), (108, 66), 5.6, 4.8) | capsule_mask(H, W, (108, 66), (114, 58), 5.0, 4.4)
    shade_impasto(arr, r_arm, PAL_IRON * 0.88, base_value=0.30, cinder_veins=0.65, seed=165)

    ux, uy = 0.42, 0.91
    nx, ny = -uy, ux
    hilt_c = (113.0, 46.0)
    pommel = (hilt_c[0] - ux * 15.0, hilt_c[1] - uy * 15.0)
    cross_c = (hilt_c[0] + ux * 13.0, hilt_c[1] + uy * 13.0)
    tip_p = (cross_c[0] + ux * 82.0, cross_c[1] + uy * 82.0)

    shade_impasto(arr, capsule_mask(H, W, pommel, cross_c, 2.6, 2.8), PAL_IRON, base_value=0.30, seed=170)
    shade_impasto(arr, capsule_mask(H, W, pommel, pommel, 4.4, 4.4), PAL_BRONZE, base_value=0.35, patina_verdigris=0.35, seed=171)

    # 宽厚黑铁墓碑巨剑刃（刻缺口与柴薪暗红火脉！）
    bw0, bw1 = 8.8, 6.8
    mid_b = (cross_c[0] + ux * 64.0, cross_c[1] + uy * 64.0)
    blade_poly = [
        (cross_c[0] + nx * bw0, cross_c[1] + ny * bw0),
        (cross_c[0] + ux * 28.0 + nx * (bw0 - 0.5), cross_c[1] + uy * 28.0 + ny * (bw0 - 0.5)),
        (cross_c[0] + ux * 33.0 + nx * (bw0 - 3.8), cross_c[1] + uy * 33.0 + ny * (bw0 - 3.8)),
        (cross_c[0] + ux * 38.0 + nx * (bw0 - 0.9), cross_c[1] + uy * 38.0 + ny * (bw0 - 0.9)),
        (mid_b[0] + nx * bw1, mid_b[1] + ny * bw1),
        tip_p,
        (mid_b[0] - nx * bw1, mid_b[1] - ny * bw1),
        (cross_c[0] - nx * bw0, cross_c[1] - ny * bw0),
    ]
    shade_impasto(arr, poly_mask(H, W, blade_poly), PAL_IRON, base_value=0.31, edge_bevel=0.44,
                  cinder_veins=1.18, cinder_angle_deg=65,
                  cinder_origin=(cross_c[0] + ux * 36, cross_c[1] + uy * 36), bounce_color=bounce, seed=175)

    # 庄严哥特古青铜十字墓碑横梁（四端斜削箭尾！）
    cw = 23.0
    cross_poly = [
        (cross_c[0] - ux * 3.8 + nx * (cw - 3), cross_c[1] - uy * 3.8 + ny * (cw - 3)),
        (cross_c[0] + nx * cw, cross_c[1] + ny * cw),
        (cross_c[0] + ux * 4.8 + nx * (cw - 3), cross_c[1] + uy * 4.8 + ny * (cw - 3)),
        (cross_c[0] + ux * 5.6 - nx * (cw - 3), cross_c[1] + uy * 5.6 - ny * (cw - 3)),
        (cross_c[0] - nx * cw, cross_c[1] - ny * cw),
        (cross_c[0] - ux * 4.6 - nx * (cw - 3), cross_c[1] - uy * 4.6 - ny * (cw - 3)),
    ]
    shade_impasto(arr, poly_mask(H, W, cross_poly), PAL_BRONZE, base_value=0.33, patina_verdigris=0.45,
                  edge_bevel=0.36, cinder_veins=0.55, cinder_origin=cross_c, seed=178)

    im_t = Image.fromarray(arr, "RGBA")
    d = ImageDraw.Draw(im_t)
    d.line([cross_c, (cross_c[0] + ux * 68, cross_c[1] + uy * 68)], fill=tuple(OUTLINE), width=3)
    d.line([cross_c, (cross_c[0] + ux * 62, cross_c[1] + uy * 62)], fill=(196, 48, 30, 255), width=1)
    d.ellipse([(cross_c[0] - 3, cross_c[1] - 3), (cross_c[0] + 3, cross_c[1] + 3)], fill=tuple(EMBER_GOLD), outline=tuple(OUTLINE))
    arr[:] = np.array(im_t)

    # 8. 前侧多层尖刺巨肩甲与左臂重铠手（搭扶剑柄，绝不显得臃肿！）
    l_arm = capsule_mask(H, W, (60, 56), (68, 72), 6.0, 5.2) | capsule_mask(H, W, (68, 72), (104, 52), 5.2, 4.6)
    shade_impasto(arr, l_arm, PAL_IRON, base_value=0.32, cinder_veins=0.95,
                  cinder_angle_deg=20, cinder_origin=(78, 66), bounce_color=bounce, seed=185)
    # 两层叠片锋利斜肩甲
    p_lo = poly_mask(H, W, [(42, 60), (54, 46), (73, 50), (72, 65), (50, 69)])
    p_hi = poly_mask(H, W, [(38, 52), (52, 38), (70, 42), (68, 55), (46, 58)])
    shade_impasto(arr, p_lo, PAL_IRON, base_value=0.33, edge_bevel=0.38, cinder_veins=0.85, cinder_origin=(64, 58), seed=188)
    shade_impasto(arr, p_hi, PAL_IRON, base_value=0.35, edge_bevel=0.44, cinder_veins=0.75, cinder_origin=(64, 52), seed=190)
    for sp in [[(42, 44), (33, 35), (48, 40)], [(56, 39), (53, 30), (62, 39)]]:
        shade_impasto(arr, poly_mask(H, W, sp), PAL_IRON, base_value=0.36, edge_bevel=0.42, seed=192)
    # 剑柄上紧握的冷铁护手
    shade_impasto(arr, poly_mask(H, W, [(102, 45), (114, 42), (116, 52), (104, 54)]),
                  PAL_IRON, base_value=0.35, edge_bevel=0.40, seed=195)

    return finalize_dark_outline(arr)


# =============================================================================
# 4. 定妆 ②：P2「破棺秽渊 · 爆甲克系薪王巨兽」（非对称畸变恐怖美学！）
#    焦黑暗红血肉触须 + 惨白外翻参差骨刺 + 残碎爆甲铁片 + 胸口裂开胸炮炉口 + 错落炽金血瞳 + 薪王柴薪火纹！
# =============================================================================
def paint_p2_eldritch_abomination() -> Image.Image:
    W, H = 180, 148
    FLOOR = 136
    arr = np.zeros((H, W, 4), dtype=np.uint8)
    bounce = np.array([112, 22, 20], dtype=np.float32)
    core_c = (94.0, 68.0)

    # 1. 非对称狂乱盘曲的【后景深渊暗红巨触须】（一条冲天鞭起、一条拖拽地面，彻底告别对称章鱼！）
    back_tents = [
        # 左后高高狂扬蓄鞭的巨蟒血肉触手！
        ([(64, 64), (34, 54), (18, 30), (28, 10)], 9.5, 2.0, 201),
        # 左下死死抠住石板的粗重后支撑触手
        ([(66, 98), (38, 108), (22, 122), (8, FLOOR)], 11.0, 3.0, 202),
        # 右后斜刺伸出的细长绞杀触须
        ([(114, 62), (144, 52), (160, 34), (168, 18)], 7.5, 1.6, 203),
    ]
    for ctrl, r0, r1, sd in back_tents:
        tm = ribbon_mask(H, W, ctrl, r0, r1)
        shade_impasto(arr, tm, PAL_FLESH * 0.85, base_value=0.26, cinder_veins=1.05,
                      cinder_angle_deg=35, cinder_origin=core_c, bounce_color=bounce, grain_strength=0.22, seed=sd)
        # 触须外沿参差生出的惨白锋利骨倒刺
        pts = sample_bezier(ctrl, 14)
        for k in range(3, len(pts) - 1, 2):
            px, py = pts[k]
            vx = pts[k][0] - pts[k - 1][0]
            vy = pts[k][1] - pts[k - 1][1]
            vl = max(1e-4, math.hypot(vx, vy))
            nx, ny = -vy / vl, vx / vl
            sp = [(px - vx / vl * 2, py - vy / vl * 2), (px + nx * 6.8, py + ny * 6.8), (px + vx / vl * 2, py + vy / vl * 2)]
            shade_impasto(arr, poly_mask(H, W, sp), PAL_BONE * 0.88, base_value=0.40, seed=sd + k)

    # 2. 弓背前倾、扭曲胀大的【畸变薪王半人血肉躯体】（左肩高耸爆甲、右胸撕裂前凸，极具克系压迫感！）
    # 后背冲破皮肉的惨白弯刺脊骨
    for ctrl, r0, r1, sd in [
        ([(60, 44), (44, 28), (36, 12)], 4.8, 0.9, 210),
        ([(70, 34), (58, 18), (54, 4)], 4.2, 0.9, 211),
        ([(84, 30), (80, 14), (82, 3)], 3.8, 0.9, 212),
    ]:
        shade_impasto(arr, ribbon_mask(H, W, ctrl, r0, r1), PAL_BONE, base_value=0.38,
                      edge_bevel=0.40, bounce_color=bounce, seed=sd)

    # 主血肉柱体（微微前倾弓背的巨兽剪影，保留从 P1 重铠撕裂爆甲的悲壮轮廓！）
    torso_pts = [
        (56, 48), (68, 30), (96, 26), (118, 42), (124, 68),
        (114, 102), (104, 124), (72, 124), (56, 104), (48, 76),
    ]
    shade_impasto(arr, poly_mask(H, W, torso_pts), PAL_FLESH, base_value=0.28, cinder_veins=1.45,
                  cinder_angle_deg=26, cinder_origin=core_c, bounce_color=bounce, grain_strength=0.24, seed=220)

    # 被内部血肉活生生撑爆卷曲的【残破黑铁肩甲碎片 + 扯断锁链】（绝妙叙事衔接！）
    for sp, sd in [
        ([(42, 62), (48, 42), (66, 44), (62, 58), (48, 66)], 222),
        ([(50, 96), (66, 94), (68, 108), (52, 110)], 223),
    ]:
        shade_impasto(arr, poly_mask(H, W, sp), PAL_IRON, base_value=0.32, edge_bevel=0.44,
                      cinder_veins=1.15, cinder_origin=core_c, seed=sd)
    draw_impasto_chain(arr, [(54, 60), (46, 80), (42, 102)], link_step=4.5)

    # 3. 3 条极度粗壮扭曲的【前景主支撑与猎杀克系巨触须】（牢牢抓死玄武石板 + 苍白尖爪骨刺！）
    front_tents = [
        # 左前巨触须稳住后坐力
        ([(70, 104), (54, 116), (42, 128), (24, FLOOR)], 12.2, 3.8, 228),
        # 中下盘绕触须
        ([(88, 108), (82, 122), (74, 132), (62, FLOOR)], 10.5, 3.4, 229),
        # 右前暴烈前探猎杀巨触手（微微翘起钩向右侧玩家方向！）
        ([(108, 96), (128, 110), (144, 122), (162, 134)], 11.8, 3.2, 230),
        # 胸侧下方伸出的狰狞狂乱细触鞭
        ([(114, 78), (138, 86), (156, 76), (166, 62)], 6.5, 1.4, 231),
    ]
    for ctrl, r0, r1, sd in front_tents:
        tm = ribbon_mask(H, W, ctrl, r0, r1)
        shade_impasto(arr, tm, PAL_FLESH, base_value=0.30, cinder_veins=1.22,
                      cinder_angle_deg=22, cinder_origin=core_c, bounce_color=bounce, grain_strength=0.22, seed=sd)
        # 触须外沿参差尖锐斜刺的惨白骨棘/裂齿（拒绝呆板圆扣子吸盘，恐怖感拉满！）
        pts = sample_bezier(ctrl, 14)
        for k in range(3, len(pts) - 1, 2):
            px, py = pts[k]
            vx = pts[k][0] - pts[k - 1][0]
            vy = pts[k][1] - pts[k - 1][1]
            vl = max(1e-4, math.hypot(vx, vy))
            nx, ny = -vy / vl, vx / vl
            scale_sp = 4.6 if (k % 4 == 1) else 3.2
            side = 1.0 if (px >= 90) else -1.0
            sp = [
                (px - vx / vl * 1.8, py - vy / vl * 1.8),
                (px + nx * scale_sp * side + vx / vl * 1.4, py + ny * scale_sp * side + vy / vl * 1.4),
                (px + vx / vl * 1.6, py + vy / vl * 1.6),
            ]
            shade_impasto(arr, poly_mask(H, W, sp), PAL_BONE * 0.90, base_value=0.38, seed=sd + k)

    # 4. ★★★ 撕裂胸腔深处的【渊心焚世胸炮巨口】（X 轴巨型激光炮口！）★★★
    yy, xx = np.mgrid[0:H, 0:W]
    # 略微斜裂的非规则深渊巨口
    cd = np.hypot((xx - core_c[0]) / 16.5, (yy - core_c[1]) / 22.0)
    nw = make_value_noise(H, W, 3.6, 240)
    eff = cd - (nw - 0.5) * 0.28
    arr[eff <= 1.15] = OUTLINE
    arr[eff <= 0.96] = [74, 10, 18, 255]
    arr[eff <= 0.78] = EMBER_DEEP
    arr[eff <= 0.58] = EMBER_RED
    arr[eff <= 0.42] = EMBER_ORANGE
    arr[eff <= 0.28] = EMBER_GOLD
    arr[eff <= 0.16] = EMBER_WHITE

    # 5. ★ 参差不齐、撕破血肉向外狂卷的【7 根惨白外翻巨骨肋】（彻底打破死板对称！）★
    ribs = [
        # 左侧向后上方狂掀的 4 根粗大苍骨肋
        ([(78, 52), (58, 42), (42, 46), (32, 58)], 5.2, 0.9, 250),
        ([(76, 65), (52, 60), (36, 70), (28, 84)], 5.6, 0.9, 251),
        ([(78, 78), (58, 80), (44, 92), (38, 106)], 4.8, 0.9, 252),
        ([(82, 88), (68, 96), (58, 108), (54, 118)], 3.8, 0.8, 253),
        # 右侧面向玩家张开的 3 根獠牙式外翻惨白胸肋（形成恐怖炮口导轨！）
        ([(110, 50), (130, 42), (146, 48), (154, 60)], 5.2, 0.9, 254),
        ([(112, 66), (134, 64), (150, 74), (156, 88)], 5.4, 0.9, 255),
        ([(108, 82), (126, 86), (140, 96), (146, 108)], 4.5, 0.8, 256),
    ]
    for ctrl, r0, r1, sd in ribs:
        rm = ribbon_mask(H, W, ctrl, r0, r1)
        shade_impasto(arr, rm, PAL_BONE, base_value=0.40, edge_bevel=0.42,
                      bounce_color=bounce, bounce_strength=0.38, cinder_veins=0.22, cinder_origin=core_c, seed=sd)

    # 6. 畸变歪斜的头颈肉瘤 + 半片挂在颅顶的【碎裂黑铁荆棘盔】 + 6 只大小悬殊【炽金血瞳】！
    head_mass = poly_mask(H, W, [(72, 44), (78, 24), (96, 18), (114, 26), (116, 44)])
    shade_impasto(arr, head_mass, PAL_FLESH, base_value=0.28, cinder_veins=1.25,
                  cinder_angle_deg=18, cinder_origin=(96, 36), bounce_color=bounce, seed=260)

    # 歪斜扣在血肉头顶右侧的半片碎裂 P1 黑铁高冠盔（让人一眼认出这就是守棺王！）
    broken_helm = poly_mask(H, W, [(88, 14), (104, 10), (116, 22), (118, 34), (98, 30), (92, 22)])
    shade_impasto(arr, broken_helm, PAL_IRON, base_value=0.34, edge_bevel=0.46,
                  cinder_veins=0.95, cinder_origin=(98, 28), seed=265)
    # 破盔顶上残留两根断刺
    shade_impasto(arr, poly_mask(H, W, [(96, 14), (93, 3), (101, 13)]), PAL_IRON, base_value=0.36, seed=266)
    shade_impasto(arr, poly_mask(H, W, [(108, 16), (117, 7), (112, 21)]), PAL_IRON, base_value=0.36, seed=267)

    # 6 只极度诡谲、大小错落的【炽金血瞳】（拒绝呆板对称！）
    draw_gold_blood_eye(arr, 94.0, 34.0, 7.6, 5.2, glow_ring=True)   # 畸变巨主瞳（凶狠凝视右方！）
    draw_gold_blood_eye(arr, 80.0, 38.0, 3.6, 2.5, glow_ring=True)
    draw_gold_blood_eye(arr, 108.0, 40.0, 4.4, 3.0, glow_ring=True)
    draw_gold_blood_eye(arr, 72.0, 52.0, 3.0, 2.2, glow_ring=True)
    draw_gold_blood_eye(arr, 88.0, 96.0, 4.2, 2.8, glow_ring=True)   # 胸口炮口下方的凝视诡瞳
    draw_gold_blood_eye(arr, 105.0, 92.0, 2.8, 2.0, glow_ring=True)

    # 炉口迸溅炽热火星
    im_t = Image.fromarray(arr, "RGBA")
    d = ImageDraw.Draw(im_t)
    for sx, sy, c in [(90, 56, EMBER_WHITE), (99, 64, EMBER_WHITE), (86, 76, EMBER_GOLD), (102, 74, EMBER_GOLD), (96, 48, EMBER_ORANGE)]:
        d.point((sx, sy), fill=tuple(c))
    arr[:] = np.array(im_t)

    return finalize_dark_outline(arr)


# =============================================================================
# 5. 定妆 ③A：「悬浮十字青铜棺（浮游炮态）」 & ③B：「西撒同款天降永眠墓碑态」
# =============================================================================
def paint_floating_coffin_turret(is_tomb_finale: bool = False) -> Image.Image:
    W, H = 104, 134
    FLOOR = 122
    arr = np.zeros((H, W, 4), dtype=np.uint8)
    bounce = np.array([112, 24, 20], dtype=np.float32)
    cx = 52.0

    # 西撒同款终结墓碑态：底部被沉重十字墓碑压碎的玄武岩裂坑 + 熄灭垂落的焦黑克系残触须与碎肋骨！
    if is_tomb_finale:
        for ctrl, r0, r1, sd in [
            ([(36, 118), (20, 120), (8, 124)], 5.8, 1.8, 301),
            ([(68, 118), (84, 120), (96, 124)], 5.8, 1.8, 302),
            ([(40, 112), (24, 108), (12, 114)], 3.8, 1.2, 303),
        ]:
            shade_impasto(arr, ribbon_mask(H, W, ctrl, r0, r1), PAL_FLESH * 0.65,
                          base_value=0.22, cinder_veins=0.18, seed=sd)
        # 一根被砸断斜探出来的苍白骨肋
        shade_impasto(arr, ribbon_mask(H, W, [(66, 112), (78, 104), (84, 96)], 3.6, 0.8),
                      PAL_BONE * 0.72, base_value=0.34, seed=304)
        # 砸碎玄武石板掀起的沉重石碎唇
        for r_pts, sd in [
            ([(16, FLOOR + 2), (28, FLOOR - 7), (42, FLOOR + 2)], 305),
            ([(62, FLOOR + 2), (76, FLOOR - 8), (88, FLOOR + 2)], 306),
            ([(34, FLOOR + 3), (52, FLOOR - 4), (70, FLOOR + 3)], 307),
        ]:
            shade_impasto(arr, poly_mask(H, W, r_pts), PAL_IRON * 0.85, base_value=0.28, seed=sd)

    y_shift = 20.0 if is_tomb_finale else 0.0

    # 浮游炮态：底部悬垂两条黑铁断链 + 聚能炮口白金炽金光核
    if not is_tomb_finale:
        draw_impasto_chain(arr, [(36, 86), (33, 100), (36, 116)], link_step=4.2)
        draw_impasto_chain(arr, [(68, 86), (71, 100), (67, 114)], link_step=4.2)
        yy, xx = np.mgrid[0:H, 0:W]
        ed = np.hypot((xx - cx) / 14.0, (yy - 103.0) / 14.0)
        arr[ed <= 1.0] = EMBER_DEEP
        arr[ed <= 0.76] = EMBER_RED
        arr[ed <= 0.54] = EMBER_ORANGE
        arr[ed <= 0.34] = EMBER_GOLD
        arr[ed <= 0.18] = EMBER_WHITE

    # 1. 极沉郁氧化千年黑青铜竖立巨棺（绝不发黄！深黑铜 + 氧化深绿锈斑 + 磨损暗金边棱）
    coffin = [
        (cx - 13, 14 + y_shift), (cx + 13, 14 + y_shift),
        (cx + 23, 34 + y_shift), (cx + 17, 98 + y_shift),
        (cx - 17, 98 + y_shift), (cx - 23, 34 + y_shift),
    ]
    shade_impasto(arr, poly_mask(H, W, coffin), PAL_BRONZE, base_value=0.28, patina_verdigris=0.52,
                  edge_bevel=0.38, cinder_veins=0.75 if not is_tomb_finale else 0.22,
                  cinder_angle_deg=14, cinder_origin=(cx, 52 + y_shift), bounce_color=bounce, seed=310)

    # 2. 正面嵌入的【哥特黑铁十字墓碑本体】（四端哥特斜尖叶雕刻 + 柴薪余烬碑纹！）
    cross_v = [
        (cx, 3 + y_shift), (cx + 8, 10 + y_shift), (cx + 8, 98 + y_shift),
        (cx, 106 + y_shift if not is_tomb_finale else FLOOR + 1),
        (cx - 8, 98 + y_shift), (cx - 8, 10 + y_shift),
    ]
    cross_h = [
        (cx - 35, 38 + y_shift), (cx - 28, 30 + y_shift), (cx + 28, 30 + y_shift),
        (cx + 35, 38 + y_shift), (cx + 28, 46 + y_shift), (cx - 28, 46 + y_shift),
    ]
    cross_mask = poly_mask(H, W, cross_v) | poly_mask(H, W, cross_h)
    shade_impasto(arr, cross_mask, PAL_IRON, base_value=0.32, edge_bevel=0.45,
                  cinder_veins=1.15 if not is_tomb_finale else 0.25,
                  cinder_angle_deg=10, cinder_origin=(cx, 38 + y_shift), bounce_color=bounce, seed=320)

    im_t = Image.fromarray(arr, "RGBA")
    d = ImageDraw.Draw(im_t)
    cy_x = 38 + y_shift
    d.line([(cx, 12 + y_shift), (cx, 94 + y_shift)], fill=tuple(OUTLINE), width=3)
    d.line([(cx - 27, cy_x), (cx + 27, cy_x)], fill=tuple(OUTLINE), width=3)
    if not is_tomb_finale:
        d.line([(cx, 13 + y_shift), (cx, 93 + y_shift)], fill=tuple(EMBER_ORANGE), width=1)
        d.line([(cx - 26, cy_x), (cx + 26, cy_x)], fill=tuple(EMBER_ORANGE), width=1)
        d.ellipse([(cx - 6, cy_x - 6), (cx + 6, cy_x + 6)], fill=tuple(EMBER_RED), outline=tuple(OUTLINE))
        d.ellipse([(cx - 3, cy_x - 3), (cx + 3, cy_x + 3)], fill=tuple(EMBER_WHITE))
    else:
        # 永眠墓碑：肃穆冷银刻纹 + 中心一豆暗红余烬，永远闭上双眼
        d.line([(cx, 13 + y_shift), (cx, 90 + y_shift)], fill=(96, 98, 120, 255), width=1)
        d.line([(cx - 25, cy_x), (cx + 25, cy_x)], fill=(96, 98, 120, 255), width=1)
        d.ellipse([(cx - 5, cy_x - 5), (cx + 5, cy_x + 5)], fill=(68, 48, 32, 255), outline=tuple(OUTLINE))
        d.point((int(cx), int(cy_x)), fill=tuple(EMBER_RED))
        for ex, ey in [(28, 72), (76, 66), (48, 16), (62, 92)]:
            d.point((ex, ey), fill=tuple(EMBER_ORANGE))
    arr[:] = np.array(im_t)

    draw_impasto_chain(arr, [(cx - 21, 62 + y_shift), (cx, 66 + y_shift), (cx + 21, 62 + y_shift)], link_step=4.2)

    return finalize_dark_outline(arr)


# =============================================================================
# 6. 渲染 2x 实机 Style B1 玄武石板高清定妆试拍展板
# =============================================================================
def build_concept_showcase():
    p1 = paint_p1_coffin_king()
    p2 = paint_p2_eldritch_abomination()
    turret = paint_floating_coffin_turret(is_tomb_finale=False)
    tomb = paint_floating_coffin_turret(is_tomb_finale=True)

    p1.save(OUT_CACHE / "coffin_king_p1_concept.png")
    p2.save(OUT_CACHE / "coffin_king_p2_concept.png")
    turret.save(OUT_CACHE / "coffin_turret_concept.png")
    tomb.save(OUT_CACHE / "coffin_tomb_finale_concept.png")

    road = Image.open(ROAD_PATH).convert("RGBA")
    ash_f0 = Image.open(ASH_PATH).convert("RGBA").crop((0, 0, 96, 96))
    reaper_f0 = Image.open(REAPER_PATH).convert("RGBA").crop((0, 0, 96, 84))
    bell_f0 = Image.open(BELL_PATH).convert("RGBA").crop((0, 0, 112, 96))

    cw, ch = 592, 330
    stage = Image.new("RGBA", (cw, ch), (14, 11, 20, 255))
    for bx in range(0, cw, road.width):
        stage.paste(road, (bx, 0))
        stage.paste(road.crop((0, 100, road.width, 198)), (bx, 232))

    # 暗红血月顶部微光氛围
    ov = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
    od = ImageDraw.Draw(ov)
    for y in range(44):
        a = int((1.0 - y / 44.0) * 90)
        od.line([(0, y), (cw, y)], fill=(40, 10, 18, a))
    stage = Image.alpha_composite(stage, ov)

    draw = ImageDraw.Draw(stage)
    row1_y = 152
    row2_y = 312
    draw.line([(0, row1_y), (cw, row1_y)], fill=(255, 212, 120, 80))
    draw.line([(0, row2_y), (cw, row2_y)], fill=(255, 212, 120, 80))
    draw.line([(0, 165), (cw, 165)], fill=(10, 8, 16, 255), width=2)

    def paste_s(im: Image.Image, scale: float, foot_y: float, x_c: int, floor_y: int, shadow_w: int = 0):
        if shadow_w > 0:
            sh = Image.new("RGBA", (shadow_w, max(6, shadow_w // 4)), (0, 0, 0, 0))
            sd = ImageDraw.Draw(sh)
            sd.ellipse([(0, 0), (shadow_w - 1, sh.height - 1)], fill=(6, 4, 12, 155))
            stage.paste(sh, (x_c - shadow_w // 2, floor_y - sh.height // 2 + 1), sh)
        nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
        s = im.resize((nw, nh), Image.NEAREST)
        stage.paste(s, (x_c - nw // 2, floor_y - round(foot_y * scale)), s)

    # Row 1: Ash | 血墓剑骸 | 吊钟苦刑徒 | 【P1 守棺苦行王】 | 【悬浮十字青铜棺】
    paste_s(ash_f0, 0.62, 90, 44, row1_y, shadow_w=24)
    paste_s(reaper_f0, 0.88, 72, 112, row1_y, shadow_w=26)
    paste_s(bell_f0, 0.86, 82, 192, row1_y, shadow_w=34)
    paste_s(p1, 0.96, 136, 342, row1_y, shadow_w=82)
    paste_s(turret, 0.82, 122, 504, row1_y - 16, shadow_w=44)

    # Row 2: Ash 对照 | 【P2 破棺秽渊 · 爆甲克系薪王巨兽】 | 【空中悬浮炮】 | 【西撒同款永眠墓碑】
    paste_s(ash_f0, 0.62, 90, 48, row2_y, shadow_w=24)
    paste_s(p2, 0.96, 136, 224, row2_y, shadow_w=104)
    paste_s(turret, 0.72, 122, 386, row2_y - 34, shadow_w=36)
    paste_s(tomb, 0.92, 122, 508, row2_y, shadow_w=68)

    out_2x = OUT_CACHE / "coffin_king_concept_showcase_2x.png"
    out_art = ARTIFACT_DIR / "coffin_king_concept_showcase_2x.png"
    zoomed = stage.resize((cw * 2, ch * 2), Image.NEAREST)
    zoomed.save(out_2x)
    zoomed.save(out_art)
    print("OK! Saved v2 concept showcase:", out_2x)


if __name__ == "__main__":
    build_concept_showcase()
