"""
EmberDown 开屏冷开场与零 AI 味主菜单（方案 B · 左翼画卷版）正式高清资产生产脚本：
全部资产以 2x~4x 超采样精绘后高质量下采样，写入 Assets/Sprites/UI/Title/，并生成轻量开源思源宋体 UI 字集：
1. emberdown_logo.png        : 纯英文 3D 金属凿刻碑铭艺术 Logo（E·MBER [贯通十字圣剑与残破玫瑰双环] DOW·N，无中文副标题）
2. cold_open_emblem.png      : 512x512 哥特十字余烬圣徽（专供 1.5s 纯黑冷开场渐燃，零文字）
3. menu_focus_brush.png      : 540x88 左凝实、右羽化消融暗金光晕底带
4. focus_underline_center.png: 140x32 对称羽化暗金微芒（用于设置开关激活态）
5. menu_cursor_sigil.png     : 44x44 哥特鎏金菱锋星芒游标（兼作定制锻铁滑块抓手）
6. hint_needle_left/right.png: 140x12 两端渐隐圣金光针（替代破折号）
7. hint_mist_backdrop.png    : 460x72 无痕深空椭圆柔雾底托（托住亮云海上的极简提示文字）
8. settings_veil_panel.png   : 792x500 无圆角古典墨染羽化设置面板 + 上下两端消融古铜雕线
9. Assets/Fonts/NotoSerifSC-UI.ttf : 思源宋体 wght=500 轻量常用汉字/英文子集（SIL OFL 免费商用）
"""

import math
from pathlib import Path
import numpy as np
from scipy.ndimage import distance_transform_edt, gaussian_filter
from PIL import Image, ImageDraw, ImageFont

PROJECT_DIR = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_DIR = PROJECT_DIR / "Assets" / "Sprites" / "UI" / "Title"
OUT_DIR.mkdir(parents=True, exist_ok=True)
FONT_OUT = PROJECT_DIR / "Assets" / "Fonts" / "NotoSerifSC-UI.ttf"
FONT_CINZEL = str(PROJECT_DIR / "Assets" / "Fonts" / "Cinzel-Bold.ttf")
FONT_NOTO_SRC = r"C:\Windows\Fonts\NotoSerifSC-VF.ttf"


def smooth_noise(h: int, w: int, sigma: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    raw = rng.standard_normal((h, w)).astype(np.float32)
    sm = gaussian_filter(raw, sigma=sigma)
    mn, mx = sm.min(), sm.max()
    return (sm - mn) / max(1e-6, mx - mn)


def render_sacred_emblem(size: int = 640, ember_glow: float = 1.0) -> Image.Image:
    """绘制哥特「余烬十字圣剑 + 残破玫瑰双环」圣徽（纯正炽白金芯 -> 熔金赤焰，绝不泛绿）。"""
    S = size
    cx, cy = S // 2, S // 2
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    r = np.sqrt(dx * dx + dy * dy)
    ang = np.arctan2(dy, dx)
    n_wear = smooth_noise(S, S, 7.0, 404)
    n_fine = smooth_noise(S, S, 2.0, 405)

    r_out = S * 0.335
    r_in = S * 0.280
    ring_out = np.exp(-((r - r_out) / (S * 0.0055)) ** 2)
    ring_in = np.exp(-((r - r_in) / (S * 0.0032)) ** 2) * 0.72
    erosion = np.clip((n_wear - 0.28) * 2.2, 0.0, 1.0)
    gap_mask = 1.0 - 0.85 * np.exp(-((ang + 2.35) / 0.22) ** 2) - 0.70 * np.exp(-((ang - 0.78) / 0.18) ** 2)
    rings = np.clip((ring_out + ring_in) * (0.45 + 0.55 * erosion) * np.clip(gap_mask, 0.0, 1.0), 0.0, 1.0)

    ray_mask = np.zeros((S, S), dtype=np.float32)
    for k in range(8):
        theta = k * math.pi / 4.0
        is_diag = (k % 2 == 1)
        ca, sa = math.cos(theta), math.sin(theta)
        along = dx * ca + dy * sa
        perp = np.abs(-dx * sa + dy * ca)
        if is_diag:
            max_len = S * 0.21
        elif k == 2:
            max_len = S * 0.47
        elif k == 6:
            max_len = S * 0.44
        else:
            max_len = S * 0.36
        t = np.clip(along / max_len, 0.0, 1.0)
        half_w = (S * (0.0055 if is_diag else 0.0115)) * np.power(np.maximum(0.0, 1.0 - t), 1.35) + 0.4
        valid = (along >= 0) & (along <= max_len)
        m = np.where(valid, np.clip(1.0 - perp / half_w, 0.0, 1.0), 0.0)
        ray_mask = np.maximum(ray_mask, m)

    diamond_d = (np.abs(dx) / (S * 0.055) + np.abs(dy) / (S * 0.072))
    core_shell = np.clip(1.0 - np.abs(diamond_d - 1.0) / 0.22, 0.0, 1.0)
    core_ember = np.exp(-(diamond_d / 0.62) ** 2)

    metal = np.clip(rings * 0.78 + ray_mask * 0.96 + core_shell * 0.95, 0.0, 1.0)
    light_grad = np.clip(0.65 - (dx + dy * 0.7) / (S * 0.95) + (n_fine - 0.5) * 0.22, 0.25, 1.05)

    r_ch = 205.0 * light_grad
    g_ch = 164.0 * light_grad
    b_ch = 114.0 * light_grad

    glow_r = np.exp(-((r / (S * 0.14)) ** 2)) * 0.58 * ember_glow
    glow_v = np.exp(-((np.abs(dx) / (S * 0.015)) ** 2 + (dy / (S * 0.38)) ** 2)) * 0.40 * ember_glow
    halo = np.clip(glow_r + glow_v, 0.0, 1.0)
    core_hot = np.clip(core_ember * ember_glow, 0.0, 1.0)

    mr, mg, mb = r_ch * metal, g_ch * metal, b_ch * metal
    hr = mr * (1.0 - halo * 0.65) + 255.0 * halo * 0.82
    hg = mg * (1.0 - halo * 0.65) + 118.0 * halo * 0.78
    hb = mb * (1.0 - halo * 0.65) + 38.0 * halo * 0.65

    out_r = np.clip(hr * (1.0 - core_hot) + 255.0 * core_hot, 0, 255)
    out_g = np.clip(hg * (1.0 - core_hot) + 216.0 * core_hot, 0, 255)
    out_b = np.clip(hb * (1.0 - core_hot) + 148.0 * core_hot, 0, 255)
    out_a = np.clip(np.maximum(metal * 238, np.maximum(halo * 195, core_hot * 250)), 0, 255)

    return Image.fromarray(np.stack([out_r, out_g, out_b, out_a], axis=2).astype(np.uint8), mode="RGBA")


def build_art_logo_en(width_out: int = 1024):
    """纯英文 3D 金属凿刻碑铭艺术 Logo（无中文副标题，极致克制高级）。"""
    W, H = 2048, 660
    cx, cy = W // 2, 330

    # 背后低透明神圣十字圣剑与破碎双环暗徽（从 EMBER 与 DOWN 正中穿心而过）
    emblem = render_sacred_emblem(size=600, ember_glow=0.88)
    emb_arr = np.array(emblem).astype(np.float32)
    emb_arr[:, :, 3] *= 0.66
    emblem_subtle = Image.fromarray(emb_arr.astype(np.uint8), mode="RGBA")

    mask_img = Image.new("L", (W, H), 0)
    md = ImageDraw.Draw(mask_img)
    f_big = ImageFont.truetype(FONT_CINZEL, 226)
    f_mid = ImageFont.truetype(FONT_CINZEL, 180)

    left_chars = [("E", f_big, -24), ("M", f_mid, 0), ("B", f_mid, 0), ("E", f_mid, 0), ("R", f_mid, 0)]
    right_chars = [("D", f_mid, 0), ("O", f_mid, 0), ("W", f_mid, 0), ("N", f_big, -24)]
    tracking = 16

    def measure(chars):
        total = 0
        ws = []
        for idx, (ch, fnt, _) in enumerate(chars):
            bb = md.textbbox((0, 0), ch, font=fnt)
            cw = bb[2] - bb[0]
            ws.append((cw, bb[0]))
            total += cw + (tracking if idx < len(chars) - 1 else 0)
        return total, ws

    lw, l_meta = measure(left_chars)
    rw, r_meta = measure(right_chars)
    center_gap = 114
    lx = cx - center_gap // 2 - lw
    rx = cx + center_gap // 2
    base_y = 240

    for (ch, fnt, y_off), (cw, bx0) in zip(left_chars, l_meta):
        md.text((lx - bx0, base_y + (y_off + 10 if fnt == f_big else 0)), ch, fill=255, font=fnt)
        lx += cw + tracking
    for (ch, fnt, y_off), (cw, bx0) in zip(right_chars, r_meta):
        md.text((rx - bx0, base_y + (y_off + 10 if fnt == f_big else 0)), ch, fill=255, font=fnt)
        rx += cw + tracking

    alpha_f = np.array(mask_img).astype(np.float32) / 255.0
    n_erode = smooth_noise(H, W, 3.6, 801)
    n_grain = smooth_noise(H, W, 1.4, 802)
    n_scratch = smooth_noise(H, W, 8.0, 803)

    dist_in = distance_transform_edt(alpha_f > 0.35).astype(np.float32)
    edge_chip = (dist_in < 3.5) & (n_erode < 0.24) & (n_grain < 0.42)
    hairline = (np.abs(n_scratch - 0.5) < 0.011) & (n_erode > 0.52) & (dist_in > 1.0)
    alpha_weathered = np.where(edge_chip, alpha_f * 0.28, alpha_f)
    alpha_weathered = np.where(hairline, alpha_weathered * 0.62, alpha_weathered)

    # V-Carved 3D 金属凿刻脊线高度场与右上圣光主照明
    ridge_h = np.minimum(dist_in / 11.5, 1.0)
    ridge_h = np.power(ridge_h, 0.72) + (n_grain - 0.5) * 0.09 + (n_erode - 0.5) * 0.08
    ridge_h = gaussian_filter(ridge_h, sigma=0.75)

    gx = np.zeros_like(ridge_h)
    gy = np.zeros_like(ridge_h)
    gx[:, 1:-1] = (ridge_h[:, 2:] - ridge_h[:, :-2]) * 0.5
    gy[1:-1, :] = (ridge_h[2:, :] - ridge_h[:-2, :]) * 0.5

    nx, ny, nz = -gx * 9.5, -gy * 9.5, np.ones_like(ridge_h)
    nlen = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nx, ny, nz = nx / nlen, ny / nlen, nz / nlen

    ndotl = np.clip(nx * 0.42 + ny * -0.78 + nz * 0.46, 0.0, 1.0)
    spec = np.power(np.clip(nx * 0.25 + ny * -0.58 + nz * 0.77, 0.0, 1.0), 14.0)

    yy = np.linspace(0.0, 1.0, H, dtype=np.float32)[:, None]
    t_vert = np.clip((yy - 0.32) / 0.36, 0.0, 1.0)
    base_r = 248.0 * (1.0 - t_vert) + 196.0 * t_vert
    base_g = 241.0 * (1.0 - t_vert) + 158.0 * t_vert
    base_b = 224.0 * (1.0 - t_vert) + 124.0 * t_vert

    bottom_ember = np.power(np.clip((t_vert - 0.55) / 0.45, 0.0, 1.0), 1.8) * np.clip(ny * 0.6 + 0.5, 0.0, 1.0)
    shade = 0.54 + 0.52 * ndotl + 0.36 * spec - 0.14 * (1.0 - n_grain)
    shade = np.where(hairline, shade * 0.55, shade)

    cr = np.clip(base_r * shade + 72.0 * bottom_ember + 32.0 * spec, 0, 255)
    cg = np.clip(base_g * shade + 24.0 * bottom_ember + 28.0 * spec, 0, 255)
    cb = np.clip(base_b * shade - 10.0 * bottom_ember + 20.0 * spec, 0, 255)
    ca = np.clip(alpha_weathered * 255.0, 0, 255)
    letters_img = Image.fromarray(np.stack([cr, cg, cb, ca], axis=2).astype(np.uint8), mode="RGBA")

    # 电影级多层柔和深空背影 + 背后圣徽 + 金属主体
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas.alpha_composite(emblem_subtle, (cx - emblem_subtle.width // 2, cy - emblem_subtle.height // 2))

    sh_w = np.zeros((H, W, 4), dtype=np.uint8)
    sh_w[:, :, 0], sh_w[:, :, 1], sh_w[:, :, 2] = 6, 9, 18
    sh_w[:, :, 3] = np.clip(gaussian_filter(alpha_f, sigma=28.0) * 245.0, 0, 255).astype(np.uint8)
    canvas.alpha_composite(Image.fromarray(sh_w, mode="RGBA"), (0, 10))

    sh_t = np.zeros((H, W, 4), dtype=np.uint8)
    sh_t[:, :, 0], sh_t[:, :, 1], sh_t[:, :, 2] = 5, 6, 14
    sh_t[:, :, 3] = np.clip(gaussian_filter(alpha_f, sigma=4.5) * 245.0, 0, 255).astype(np.uint8)
    canvas.alpha_composite(Image.fromarray(sh_t, mode="RGBA"), (0, 7))

    canvas.alpha_composite(letters_img, (0, 0))

    bbox = canvas.getbbox()
    if bbox:
        pad = 26
        canvas = canvas.crop((max(0, bbox[0] - pad), max(0, bbox[1] - pad), min(W, bbox[2] + pad), min(H, bbox[3] + pad)))
    ratio = width_out / float(canvas.width)
    logo = canvas.resize((width_out, int(round(canvas.height * ratio))), Image.Resampling.LANCZOS)
    logo.save(OUT_DIR / "emberdown_logo.png")
    print(f"Saved emberdown_logo.png: {logo.size}")


def build_ui_ornaments():
    # 1. 冷开场专属 512x512 十字余烬圣徽
    emblem = render_sacred_emblem(size=512, ember_glow=1.18)
    emblem.save(OUT_DIR / "cold_open_emblem.png")

    # 2. 左翼菜单选中态羽化光晕底带 (540x88, 2x 高清)
    def make_brush(w, h, centered):
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        tx = xx / max(1.0, w - 1.0)
        ty = (yy - (h - 1) * 0.5) / max(1.0, h * 0.5)
        if centered:
            env_x = np.power(np.maximum(0.0, 1.0 - np.abs(tx * 2.0 - 1.0)), 1.55)
        else:
            env_x = np.power(np.clip(tx * 8.0, 0.0, 1.0), 0.7) * np.power(np.maximum(0.0, 1.0 - tx), 1.65)
        env_y = np.exp(-(ty / 0.62) ** 2)
        glow = env_x * env_y
        hairline = env_x * np.exp(-((yy - (h - 6.0)) / 1.45) ** 2)
        r = np.clip(226 * glow * 0.45 + 255 * hairline * 0.96, 0, 255)
        g = np.clip(162 * glow * 0.35 + 196 * hairline * 0.82, 0, 255)
        b = np.clip(96 * glow * 0.20 + 114 * hairline * 0.50, 0, 255)
        a = np.clip(glow * 64.0 + hairline * 185.0, 0, 255)
        return Image.fromarray(np.stack([r, g, b, a], axis=2).astype(np.uint8), mode="RGBA")

    make_brush(540, 88, centered=False).save(OUT_DIR / "menu_focus_brush.png")
    make_brush(140, 32, centered=True).save(OUT_DIR / "focus_underline_center.png")

    # 3. 哥特鎏金菱锋星芒游标 (44x44, 2x 高清，兼作定制锻铁滑块抓手)
    S = 88
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    c = (S - 1) * 0.5
    dx, dy = np.abs(xx - c), np.abs(yy - c)
    star_h = np.clip(1.0 - (dx / (S * 0.46) + dy / (S * 0.14)), 0.0, 1.0)
    star_v = np.clip(1.0 - (dx / (S * 0.14) + dy / (S * 0.40)), 0.0, 1.0)
    core = np.clip(1.0 - (dx / (S * 0.22) + dy / (S * 0.22)), 0.0, 1.0)
    shape = np.maximum(np.maximum(star_h, star_v), core)
    halo = np.exp(-((dx * dx + dy * dy) / ((S * 0.28) ** 2))) * 0.48
    r = np.clip(255.0 * np.clip(shape * 1.15 + halo, 0, 1), 0, 255)
    g = np.clip(218.0 * shape + 148.0 * halo, 0, 255)
    b = np.clip(142.0 * shape + 62.0 * halo, 0, 255)
    a = np.clip(np.maximum(shape * 255.0, halo * 165.0), 0, 255)
    sigil = Image.fromarray(np.stack([r, g, b, a], axis=2).astype(np.uint8), mode="RGBA").resize((44, 44), Image.Resampling.LANCZOS)
    sigil.save(OUT_DIR / "menu_cursor_sigil.png")

    # 4. 两端消融极细圣金光针（替代键盘破折号）
    nw, nh = 140, 12
    n_right = np.zeros((nh, nw, 4), dtype=np.uint8)
    for px in range(nw):
        t = px / float(nw - 1)
        fade = math.sin(min(1.0, t * 4.5) * math.pi * 0.5) * ((1.0 - t) ** 1.6)
        for py in (5, 6):
            w_y = 1.0 if py == 5 else 0.55
            n_right[py, px] = (238, 202, 142, int(np.clip(fade * w_y * 205, 0, 255)))
    img_r = Image.fromarray(n_right, mode="RGBA")
    img_r.save(OUT_DIR / "hint_needle_right.png")
    img_r.transpose(Image.Transpose.FLIP_LEFT_RIGHT).save(OUT_DIR / "hint_needle_left.png")

    # 5. 无痕深空椭圆柔雾底托（边缘严格平滑归零，绝对零矩形边！）
    mw, mh = 460, 72
    yy, xx = np.mgrid[0:mh, 0:mw].astype(np.float32)
    nx = (xx - mw * 0.5) / (mw * 0.48)
    ny = (yy - mh * 0.5) / (mh * 0.48)
    r2 = nx * nx + ny * ny
    # 余弦平方包络：r >= 1.0 时严格为 0，零硬切边！
    win = np.where(r2 < 1.0, np.power(np.maximum(0.0, 1.0 - r2), 2.4), 0.0)
    m_arr = np.zeros((mh, mw, 4), dtype=np.uint8)
    m_arr[:, :, 0], m_arr[:, :, 1], m_arr[:, :, 2] = 6, 9, 18
    m_arr[:, :, 3] = np.clip(win * 150.0, 0, 255).astype(np.uint8)
    Image.fromarray(m_arr, mode="RGBA").save(OUT_DIR / "hint_mist_backdrop.png")

    # 6. 无圆角古典墨染设置底幕 + 上下两端消融古铜细边线 (792x500, 2x 高清)
    pw, ph = 792, 500
    yy, xx = np.mgrid[0:ph, 0:pw].astype(np.float32)
    tx = xx / float(pw - 1)
    ty = yy / float(ph - 1)
    edge_x = np.clip(tx * 10.0, 0.0, 1.0) * np.clip((1.0 - tx) * 7.5, 0.0, 1.0)
    edge_y = np.clip(ty * 10.0, 0.0, 1.0) * np.clip((1.0 - ty) * 10.0, 0.0, 1.0)
    arr = np.zeros((ph, pw, 4), dtype=np.uint8)
    arr[:, :, 0], arr[:, :, 1], arr[:, :, 2] = 8, 10, 18
    arr[:, :, 3] = np.clip(edge_x * edge_y * 218.0, 0, 255).astype(np.uint8)
    fade_x = np.power(np.maximum(0.0, np.sin(np.clip(tx[0], 0.0, 1.0) * math.pi)), 1.45)
    for ly in (8, 9, ph - 10, ph - 9):
        w_l = 1.0 if ly in (8, ph - 9) else 0.45
        arr[ly, :, 0], arr[ly, :, 1], arr[ly, :, 2] = 216, 178, 120
        arr[ly, :, 3] = np.clip(fade_x * w_l * 175.0, 0, 255).astype(np.uint8)
    Image.fromarray(arr, mode="RGBA").save(OUT_DIR / "settings_veil_panel.png")
    print("Saved all Title UI ornament textures ->", OUT_DIR)


def build_noto_serif_subset():
    """
    将 SIL OFL 开源思源宋体实例化 wght=500 并子集化为轻量古典 UI 字体（仅涵盖常用前端/菜单/选人/设定/数字英文汉字），
    搭配 LXGWWenKai fallback 永不缺字，同时让导出包增加体积 < 120KB！
    """
    from fontTools.ttLib import TTFont
    from fontTools.varLib.instancer import instantiateVariableFont
    from fontTools.subset import Subsetter, Options

    chars = (
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789%./:-+()[]!?,·— "
        "启程开始继续设定设置退出游戏返回确认取消关闭主音量音乐音效静音显示模式窗口全屏画质"
        "余烬坠落灰烬剑士按任意键点击屏幕角色选择武装技能被动简介锁定即将实装"
        "继续游戏重新开始返回主菜单暂停地牢战区首领遗物改造篝火黑市奇遇宝箱"
        "左右上下移动攻击换弹闪避切换近战远程武器弹药生命护盾金币层数房间"
        "开关闭高清默认流畅极简暗黑血月炼狱天堂第一二三四五幕"
    )
    font = TTFont(FONT_NOTO_SRC)
    inst = instantiateVariableFont(font, {"wght": 500}, inplace=False)
    opts = Options()
    opts.layout_features = ["*"]
    opts.hinting = False
    subsetter = Subsetter(options=opts)
    subsetter.populate(text=chars)
    subsetter.subset(inst)
    inst.save(str(FONT_OUT))
    print(f"Saved lightweight NotoSerifSC-UI.ttf: {FONT_OUT.stat().st_size / 1024:.1f} KB")


if __name__ == "__main__":
    build_art_logo_en(1024)
    build_ui_ornaments()
    build_noto_serif_subset()
