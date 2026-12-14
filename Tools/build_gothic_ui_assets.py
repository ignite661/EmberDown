"""
EmberDown 全前端统一零 AI 味哥特 UI 资产生产脚本（Phase 2）：
严格对齐主菜单 TitleScreenUi 的电影级古典厚涂油画 + 墨染羽化 + 古铜雕线美学，
生成高分辨率 2x~4x 精绘 UI 装饰件与全量脚本自动采集版 NotoSerifSC-UI.ttf 字体子集。
"""

import math
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image

PROJECT_DIR = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_DIR = PROJECT_DIR / "Assets" / "Sprites" / "UI" / "Gothic"
OUT_DIR.mkdir(parents=True, exist_ok=True)
FONT_OUT = PROJECT_DIR / "Assets" / "Fonts" / "NotoSerifSC-UI.ttf"
FONT_NOTO_SRC = r"C:\Windows\Fonts\NotoSerifSC-VF.ttf"
PREVIEW_PATH = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\61ed035d-69ec-45b2-96c4-11350bd9c4bd\scratch\gothic_ui_assets_sheet.png")
PREVIEW_PATH.parent.mkdir(parents=True, exist_ok=True)


def smooth_noise(h: int, w: int, sigma: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    raw = rng.standard_normal((h, w)).astype(np.float32)
    sm = gaussian_filter(raw, sigma=sigma)
    mn, mx = sm.min(), sm.max()
    return (sm - mn) / max(1e-6, mx - mn)


def build_dossier_veil_left():
    """选人界面左翼无缝墨染羽化底幕（600x720，右侧严格归零无矩形边）。"""
    W, H = 600, 720
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    tx = xx / float(W - 1)
    ty = yy / float(H - 1)

    # 左侧 0..0.46 沉稳墨蓝暗幕，0.46..0.98 按平滑余弦完全消融至 0
    t_fade = np.clip((tx - 0.34) / 0.64, 0.0, 1.0)
    horiz = np.power(0.5 * (1.0 + np.cos(t_fade * math.pi)), 1.35)
    horiz = np.where(tx >= 0.98, 0.0, horiz)

    # 轻微暗角加深上下边缘，中间稍微通透一点点
    vert_depth = 0.86 + 0.14 * np.power(np.abs(ty * 2.0 - 1.0), 1.6)
    noise = smooth_noise(H, W, 18.0, 901)

    arr = np.zeros((H, W, 4), dtype=np.uint8)
    arr[:, :, 0] = np.clip(6.0 + noise * 4.0, 0, 255).astype(np.uint8)
    arr[:, :, 1] = np.clip(8.0 + noise * 4.0, 0, 255).astype(np.uint8)
    arr[:, :, 2] = np.clip(16.0 + noise * 6.0, 0, 255).astype(np.uint8)
    arr[:, :, 3] = np.clip(horiz * vert_depth * 204.0, 0, 255).astype(np.uint8)
    img = Image.fromarray(arr, mode="RGBA")
    img.save(OUT_DIR / "dossier_veil_left.png")
    return img


def build_modal_veil_panel():
    """通用电影级宽幅古典墨染羽化弹窗底幕（1120x560，零圆角 + 上下消融古铜雕线与顶部微菱徽）。"""
    W, H = 1120, 560
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    tx = xx / float(W - 1)
    ty = yy / float(H - 1)

    edge_x = np.clip(tx * 18.0, 0.0, 1.0) * np.clip((1.0 - tx) * 18.0, 0.0, 1.0)
    edge_y = np.clip(ty * 14.0, 0.0, 1.0) * np.clip((1.0 - ty) * 14.0, 0.0, 1.0)
    env = np.power(edge_x * edge_y, 0.85)
    noise = smooth_noise(H, W, 24.0, 902)

    r = np.full((H, W), 8.0, dtype=np.float32) + noise * 4.0
    g = np.full((H, W), 10.0, dtype=np.float32) + noise * 4.0
    b = np.full((H, W), 18.0, dtype=np.float32) + noise * 7.0
    a = env * 234.0

    # 上下两端消融古铜双细边线
    fade_x = np.power(np.maximum(0.0, np.sin(np.clip(tx[0], 0.0, 1.0) * math.pi)), 1.35)
    for ly, strength in [(10, 0.92), (11, 0.45), (15, 0.25), (H - 16, 0.25), (H - 12, 0.45), (H - 11, 0.92)]:
        line_a = fade_x * strength * 195.0
        w = line_a / 255.0
        r[ly, :] = r[ly, :] * (1.0 - w) + 216.0 * w
        g[ly, :] = g[ly, :] * (1.0 - w) + 178.0 * w
        b[ly, :] = b[ly, :] * (1.0 - w) + 118.0 * w
        a[ly, :] = np.maximum(a[ly, :], line_a)

    # 顶部中央极克制鎏金菱形小节点
    cx, cy = W * 0.5, 11.0
    dd = np.abs(xx - cx) / 14.0 + np.abs(yy - cy) / 6.5
    dia = np.clip(1.0 - dd, 0.0, 1.0)
    dia_glow = np.exp(-((xx - cx) ** 2 / 420.0 + (yy - cy) ** 2 / 64.0)) * 0.45
    dm = np.clip(dia * 0.95 + dia_glow, 0.0, 1.0)
    r = np.clip(r * (1.0 - dm) + 244.0 * dm, 0, 255)
    g = np.clip(g * (1.0 - dm) + 206.0 * dm, 0, 255)
    b = np.clip(b * (1.0 - dm) + 138.0 * dm, 0, 255)
    a = np.clip(np.maximum(a, dm * 235.0), 0, 255)

    img = Image.fromarray(np.stack([r, g, b, a], axis=2).astype(np.uint8), mode="RGBA")
    img.save(OUT_DIR / "modal_veil_panel.png")
    return img


def build_ornament_dividers():
    """替代 Unicode ◆ 和直板线条的古铜雕花分割线（居中版 & 左锚版）。"""
    # 1. 居中对称版 (480x20)
    W, H = 480, 20
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = (W - 1) * 0.5, (H - 1) * 0.5
    tx = xx / float(W - 1)
    line_x = np.power(np.maximum(0.0, np.sin(tx * math.pi)), 1.65)
    line_y = np.exp(-((yy - cy) / 1.15) ** 2)
    line = line_x * line_y

    # 中央菱形微星
    dx, dy = np.abs(xx - cx), np.abs(yy - cy)
    dia = np.clip(1.0 - (dx / 9.5 + dy / 5.5), 0.0, 1.0)
    halo = np.exp(-(dx * dx / 180.0 + dy * dy / 28.0)) * 0.45
    shape = np.clip(np.maximum(line * 0.85, dia), 0.0, 1.0)
    r = np.clip(226.0 * shape + 255.0 * halo * 0.45, 0, 255)
    g = np.clip(186.0 * shape + 196.0 * halo * 0.35, 0, 255)
    b = np.clip(124.0 * shape + 118.0 * halo * 0.25, 0, 255)
    a = np.clip(np.maximum(shape * 225.0, halo * 135.0), 0, 255)
    img_c = Image.fromarray(np.stack([r, g, b, a], axis=2).astype(np.uint8), mode="RGBA")
    img_c.save(OUT_DIR / "ornament_divider_center.png")

    # 2. 左锚渐隐版 (360x14，左端小菱星，向右拉丝消融，专配选人页角色名下方)
    W2, H2 = 360, 14
    yy, xx = np.mgrid[0:H2, 0:W2].astype(np.float32)
    cy2 = (H2 - 1) * 0.5
    lx = 10.0
    dx2, dy2 = np.abs(xx - lx), np.abs(yy - cy2)
    dia2 = np.clip(1.0 - (dx2 / 6.5 + dy2 / 4.2), 0.0, 1.0)
    tx2 = np.clip((xx - lx) / float(W2 - lx), 0.0, 1.0)
    tail = np.where(xx >= lx, np.power(1.0 - tx2, 1.75), 0.0) * np.exp(-((yy - cy2) / 1.05) ** 2)
    sh2 = np.clip(np.maximum(tail * 0.86, dia2), 0.0, 1.0)
    r2 = np.clip(232.0 * sh2, 0, 255)
    g2 = np.clip(192.0 * sh2, 0, 255)
    b2 = np.clip(130.0 * sh2, 0, 255)
    a2 = np.clip(sh2 * 225.0, 0, 255)
    img_l = Image.fromarray(np.stack([r2, g2, b2, a2], axis=2).astype(np.uint8), mode="RGBA")
    img_l.save(OUT_DIR / "ornament_divider_left.png")
    return img_c, img_l


def build_hp_drop_icon():
    """哥特猩红余烬心晶微标（48x48，彻底取代 Unicode ♥）。"""
    S = 96
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    cx, cy = (S - 1) * 0.5, (S - 1) * 0.52
    dx = (xx - cx) / (S * 0.36)
    dy = (yy - cy) / (S * 0.42)

    # 平滑连续哥特血晶鸢尾菱形（上微收下长锋，零阶跃断层！）
    blend = 1.0 / (1.0 + np.exp(-dy * 5.0))
    width_f = 0.74 * (1.0 - blend) + 0.84 * blend
    d = np.abs(dx) / width_f + np.abs(dy)
    body = np.clip((1.0 - d) * 14.0, 0.0, 1.0)
    rim = np.clip(1.0 - np.abs(d - 0.96) * 9.0, 0.0, 1.0)
    facet = np.clip(0.55 - dx * 0.45 - dy * 0.38, 0.18, 1.15)
    spec = np.exp(-(((dx + 0.16) / 0.18) ** 2 + ((dy + 0.22) / 0.22) ** 2)) * 0.75 * body
    halo = np.exp(-((d / 1.15) ** 2)) * 0.35

    r = np.clip((218.0 * facet + 90.0 * spec) * body + 220.0 * rim * 0.65 + 255.0 * halo * 0.35, 0, 255)
    g = np.clip((38.0 * facet + 78.0 * spec) * body + 178.0 * rim * 0.55 + 72.0 * halo * 0.25, 0, 255)
    b = np.clip((58.0 * facet + 62.0 * spec) * body + 122.0 * rim * 0.45 + 48.0 * halo * 0.20, 0, 255)
    a = np.clip(np.maximum(np.maximum(body * 250.0, rim * 235.0), halo * 120.0), 0, 255)
    img = Image.fromarray(np.stack([r, g, b, a], axis=2).astype(np.uint8), mode="RGBA").resize((48, 48), Image.Resampling.LANCZOS)
    img.save(OUT_DIR / "icon_hp_drop.png")
    return img


def build_slot_frames():
    """锻铁切角方形铭牌框（待机态 & 选中鎏金菱冠态，128x128，零圆角！）。"""
    S = 128
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)

    def render(selected: bool):
        pad = 6.0
        dist_l = xx - pad
        dist_r = (S - 1 - pad) - xx
        dist_t = yy - pad
        dist_b = (S - 1 - pad) - yy
        in_box = (dist_l >= 0) & (dist_r >= 0) & (dist_t >= 0) & (dist_b >= 0)
        d_edge = np.minimum(np.minimum(dist_l, dist_r), np.minimum(dist_t, dist_b))

        # 内部暗墨底
        bg_mask = in_box.astype(np.float32)
        border = np.where(in_box, np.clip(1.0 - np.abs(d_edge - 1.5) / 1.8, 0.0, 1.0), 0.0)
        inner_hair = np.where(in_box, np.clip(1.0 - np.abs(d_edge - 6.0) / 1.2, 0.0, 1.0), 0.0) * 0.35

        # 四角精细金属护角
        corner_x = np.minimum(dist_l, dist_r)
        corner_y = np.minimum(dist_t, dist_b)
        is_corner = in_box & ((corner_x < 16.0) & (corner_y < 16.0)) & ((corner_x < 4.5) | (corner_y < 4.5))
        corner_m = is_corner.astype(np.float32)

        r = np.zeros((S, S), dtype=np.float32)
        g = np.zeros((S, S), dtype=np.float32)
        b = np.zeros((S, S), dtype=np.float32)
        a = np.zeros((S, S), dtype=np.float32)

        if selected:
            # 温润暗曜石底 + 底部极微余烬反光
            grad = np.clip((yy - pad) / (S - 2 * pad), 0.0, 1.0)
            r += (16.0 + 20.0 * grad) * bg_mask
            g += (12.0 + 10.0 * grad) * bg_mask
            b += (22.0 + 6.0 * grad) * bg_mask
            a = np.maximum(a, bg_mask * 218.0)

            metal = np.clip(border + inner_hair * 0.7 + corner_m * 0.9, 0.0, 1.0)
            r = r * (1.0 - metal) + 240.0 * metal
            g = g * (1.0 - metal) + 196.0 * metal
            b = b * (1.0 - metal) + 124.0 * metal
            a = np.maximum(a, metal * 252.0)

            # 顶部中央极精致鎏金菱形冠饰
            cx, cy = (S - 1) * 0.5, pad + 1.5
            dia = np.clip(1.0 - (np.abs(xx - cx) / 9.5 + np.abs(yy - cy) / 6.2), 0.0, 1.0)
            glow = np.exp(-((xx - cx) ** 2 / 220.0 + (yy - cy) ** 2 / 80.0)) * 0.52
            r = np.clip(r * (1.0 - dia) + 255.0 * dia + 255.0 * glow * 0.45, 0, 255)
            g = np.clip(g * (1.0 - dia) + 224.0 * dia + 186.0 * glow * 0.35, 0, 255)
            b = np.clip(b * (1.0 - dia) + 150.0 * dia + 96.0 * glow * 0.20, 0, 255)
            a = np.clip(np.maximum(a, np.maximum(dia * 255.0, glow * 165.0)), 0, 255)
        else:
            r += 11.0 * bg_mask
            g += 12.0 * bg_mask
            b += 20.0 * bg_mask
            a = np.maximum(a, bg_mask * 192.0)

            metal = np.clip(border * 0.85 + inner_hair * 0.45 + corner_m * 0.85, 0.0, 1.0)
            r = r * (1.0 - metal) + 114.0 * metal
            g = g * (1.0 - metal) + 108.0 * metal
            b = b * (1.0 - metal) + 128.0 * metal
            a = np.maximum(a, metal * 222.0)

        return Image.fromarray(np.stack([r, g, b, a], axis=2).astype(np.uint8), mode="RGBA")

    idle = render(False)
    sel = render(True)
    idle.save(OUT_DIR / "slot_frame_idle.png")
    sel.save(OUT_DIR / "slot_frame_selected.png")
    return idle, sel


def build_engraved_button_plaques():
    """零 AI 味精雕哑光曜石按钮铭牌（360x80，无粗像素边、无圆角胶囊，上下消融金属细线 + 左右菱铆）。"""
    W, H = 360, 80
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    tx = xx / float(W - 1)
    ty = yy / float(H - 1)

    def render(bg_top, bg_bot, line_col, wash_col, alpha_base, glow_amp):
        # 左右极微柔收边缘，上下干净平整
        ex = np.clip(tx * 22.0, 0.0, 1.0) * np.clip((1.0 - tx) * 22.0, 0.0, 1.0)
        ey = np.clip(ty * 10.0, 0.0, 1.0) * np.clip((1.0 - ty) * 10.0, 0.0, 1.0)
        mask = ex * ey

        r = bg_top[0] * (1.0 - ty) + bg_bot[0] * ty
        g = bg_top[1] * (1.0 - ty) + bg_bot[1] * ty
        b = bg_top[2] * (1.0 - ty) + bg_bot[2] * ty
        a = mask * alpha_base

        # 中央柔辉微晕
        if glow_amp > 0:
            center_glow = np.exp(-(((tx - 0.5) / 0.34) ** 2 + ((ty - 0.5) / 0.42) ** 2)) * glow_amp * mask
            r = r + wash_col[0] * center_glow
            g = g + wash_col[1] * center_glow
            b = b + wash_col[2] * center_glow

        # 上下两端消融金属雕线
        fade_x = np.power(np.maximum(0.0, np.sin(tx[0] * math.pi)), 0.72)
        for ly, w_l in [(4, 0.95), (5, 0.42), (H - 6, 0.42), (H - 5, 0.95)]:
            la = fade_x * w_l * 215.0
            wf = la / 255.0
            r[ly, :] = r[ly, :] * (1.0 - wf) + line_col[0] * wf
            g[ly, :] = g[ly, :] * (1.0 - wf) + line_col[1] * wf
            b[ly, :] = b[ly, :] * (1.0 - wf) + line_col[2] * wf
            a[ly, :] = np.maximum(a[ly, :], la)

        # 左右细竖边 + 极小菱形铆钉
        for rx in (12.0, W - 13.0):
            dia = np.clip(1.0 - (np.abs(xx - rx) / 4.2 + np.abs(yy - (H - 1) * 0.5) / 4.2), 0.0, 1.0)
            r = r * (1.0 - dia * 0.85) + line_col[0] * dia * 0.95
            g = g * (1.0 - dia * 0.85) + line_col[1] * dia * 0.95
            b = b * (1.0 - dia * 0.85) + line_col[2] * dia * 0.95
            a = np.maximum(a, dia * 210.0)

        r = np.clip(r, 0, 255)
        g = np.clip(g, 0, 255)
        b = np.clip(b, 0, 255)
        a = np.clip(a, 0, 255)
        return Image.fromarray(np.stack([r, g, b, a], axis=2).astype(np.uint8), mode="RGBA")

    imgs = {
        "btn_plaque_normal.png": render((16, 17, 28), (10, 11, 19), (154, 138, 122), (0, 0, 0), 214.0, 0.0),
        "btn_plaque_hover.png": render((28, 25, 38), (17, 15, 25), (242, 204, 136), (170, 120, 48), 232.0, 0.28),
        "btn_plaque_pressed.png": render((36, 22, 24), (22, 13, 18), (255, 168, 86), (200, 92, 32), 238.0, 0.36),
        "btn_plaque_ember.png": render((38, 20, 24), (20, 12, 18), (236, 178, 102), (210, 92, 36), 228.0, 0.32),
        "btn_plaque_disabled.png": render((13, 14, 21), (10, 11, 17), (86, 82, 96), (0, 0, 0), 168.0, 0.0),
    }
    for name, im in imgs.items():
        im.save(OUT_DIR / name)
    return imgs


def build_hurt_vignette_and_boss_backdrop():
    """1. 电影级柔化边缘受击血晕 (640x360，取代生硬的 5px 红框)
       2. 魂系极简 Boss 底部血条柔雾托底 (640x96)"""
    W, H = 640, 360
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx = (xx - W * 0.5) / (W * 0.5)
    ny = (yy - H * 0.5) / (H * 0.5)
    r = np.sqrt(nx * nx * 0.92 + ny * ny * 1.08)
    edge = np.clip((r - 0.58) / 0.52, 0.0, 1.0)
    edge = np.power(edge, 1.9)

    arr = np.zeros((H, W, 4), dtype=np.uint8)
    arr[:, :, 0] = np.clip(168.0 + 72.0 * edge, 0, 255).astype(np.uint8)
    arr[:, :, 1] = np.clip(14.0 + 18.0 * (1.0 - edge), 0, 255).astype(np.uint8)
    arr[:, :, 2] = np.clip(28.0 + 16.0 * (1.0 - edge), 0, 255).astype(np.uint8)
    arr[:, :, 3] = np.clip(edge * 175.0, 0, 255).astype(np.uint8)
    hurt_img = Image.fromarray(arr, mode="RGBA")
    hurt_img.save(OUT_DIR / "hud_vignette_hurt.png")

    # Boss bar mist backdrop
    BW, BH = 640, 96
    yy, xx = np.mgrid[0:BH, 0:BW].astype(np.float32)
    bnx = (xx - BW * 0.5) / (BW * 0.48)
    bny = (yy - BH * 0.5) / (BH * 0.48)
    br2 = bnx * bnx + bny * bny
    win = np.where(br2 < 1.0, np.power(np.maximum(0.0, 1.0 - br2), 2.1), 0.0)
    b_arr = np.zeros((BH, BW, 4), dtype=np.uint8)
    b_arr[:, :, 0], b_arr[:, :, 1], b_arr[:, :, 2] = 6, 8, 16
    b_arr[:, :, 3] = np.clip(win * 195.0, 0, 255).astype(np.uint8)
    boss_img = Image.fromarray(b_arr, mode="RGBA")
    boss_img.save(OUT_DIR / "boss_bar_backdrop.png")
    return hurt_img, boss_img


def build_complete_noto_serif_subset():
    """
    自动扫描 Scripts/**/*.cs 中出现的全部文本字符（涵盖所有 UI、遗物、奇遇、武器、角色、房间名、提示语），
    生成全覆盖零回退的轻量 NotoSerifSC-UI.ttf (wght=500)，彻底杜绝中文字体混排穿帮！
    """
    from fontTools.ttLib import TTFont
    from fontTools.varLib.instancer import instantiateVariableFont
    from fontTools.subset import Subsetter, Options

    collected = set(
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789"
        " !\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~"
        "·—…！？，。、：；（）【】《》“”‘’＋－×÷％"
        "启程开始继续设定设置退出游戏返回确认取消关闭主音量音乐音效静音显示模式窗口全屏画质"
        "余烬坠落灰烬剑士按任意键点击屏幕角色选择武装技能被动简介锁定即将实装未解锁"
        "继续征途重开本层返回选人暂停地牢战区首领遗物改造篝火黑市奇遇宝箱"
    )
    scripts_root = PROJECT_DIR / "Scripts"
    for cs_path in scripts_root.rglob("*.cs"):
        try:
            text = cs_path.read_text(encoding="utf-8")
        except Exception:
            continue
        for ch in text:
            code = ord(ch)
            # 收集全部基本中文、扩展标点与常见符号（跳过纯控制字符）
            if (0x4E00 <= code <= 0x9FFF) or (0x3000 <= code <= 0x303F) or (0xFF00 <= code <= 0xFFEF) or (0x2000 <= code <= 0x206F):
                collected.add(ch)

    charset_str = "".join(sorted(collected))
    font = TTFont(FONT_NOTO_SRC)
    inst = instantiateVariableFont(font, {"wght": 500}, inplace=False)
    opts = Options()
    opts.layout_features = ["*"]
    opts.hinting = False
    subsetter = Subsetter(options=opts)
    subsetter.populate(text=charset_str)
    subsetter.subset(inst)
    inst.save(str(FONT_OUT))
    print(f"Saved full-coverage NotoSerifSC-UI.ttf ({len(collected)} glyphs): {FONT_OUT.stat().st_size / 1024:.1f} KB")


def save_preview_sheet(modal_img, div_c, div_l, hp_img, slot_idle, slot_sel, plaques):
    sheet = Image.new("RGBA", (960, 560), (14, 16, 26, 255))
    sheet.alpha_composite(modal_img.resize((520, 260), Image.Resampling.LANCZOS), (20, 20))
    sheet.alpha_composite(div_c.resize((360, 15), Image.Resampling.LANCZOS), (570, 36))
    sheet.alpha_composite(div_l.resize((280, 12), Image.Resampling.LANCZOS), (570, 68))
    sheet.alpha_composite(hp_img, (570, 100))
    sheet.alpha_composite(slot_idle.resize((96, 96), Image.Resampling.LANCZOS), (640, 96))
    sheet.alpha_composite(slot_sel.resize((96, 96), Image.Resampling.LANCZOS), (756, 96))

    y = 305
    for idx, name in enumerate(["btn_plaque_normal.png", "btn_plaque_hover.png", "btn_plaque_ember.png", "btn_plaque_disabled.png"]):
        col = idx % 2
        row = idx // 2
        sheet.alpha_composite(plaques[name].resize((260, 58), Image.Resampling.LANCZOS), (20 + col * 290, y + row * 78))
    sheet.save(PREVIEW_PATH)
    print("Saved asset preview sheet ->", PREVIEW_PATH)


if __name__ == "__main__":
    build_dossier_veil_left()
    modal_img = build_modal_veil_panel()
    div_c, div_l = build_ornament_dividers()
    hp_img = build_hp_drop_icon()
    slot_idle, slot_sel = build_slot_frames()
    plaques = build_engraved_button_plaques()
    build_hurt_vignette_and_boss_backdrop()
    build_complete_noto_serif_subset()
    save_preview_sheet(modal_img, div_c, div_l, hp_img, slot_idle, slot_sel, plaques)
    print("All Gothic Phase-2 UI assets built cleanly!")
