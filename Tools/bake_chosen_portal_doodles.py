"""
EmberDown · 5 扇大门选定手稿高清提墨 & 3 帧活体动效烘焙管线：
将王亲手翻牌选定的 5 幅纯黑手绘简笔画（精英 v2 C / 篝火 B / 神谕 B / 黑市 B / 普通战斗 A）
永久归档至 Tools/raw_cache/chosen_portal_doodles/，随后：
  1. 精准提取纯正铁胆黑墨 Alpha（保留笔触质感，微幅加厚纤细笔划防小尺寸发虚）；
  2. 智能识别封闭内腔（如精英 C 黑影鬼脸内的犀利白眼与锯齿狂笑、篝火 B 烛芯、神谕 B 眼白高光），
     保留为炽亮暖白发光层，让五官在鲜红/暖金/苍白发光门幕中闪闪发光！
  3. 严格贴合每座门的尖拱门洞（3x 高清分辨率，配合 Godot Shader filter_linear 享受原生 1080p 零锯齿清晰度！）；
  4. 为每幅手稿生成定制的 3 帧活体手绘沸腾/火焰摇曳/羽翼呼吸动画精灵表，直接覆盖输出至
     Assets/Sprites/Environment/Gates/gate_{kind}_apparition_3f.png！
"""

import math
import shutil
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import (
    binary_dilation,
    binary_erosion,
    gaussian_filter,
    grey_erosion,
    label,
    map_coordinates,
)

PROJECT = Path(r"d:\Godot\GodotProject\EmberDown")
GATES_DIR = PROJECT / "Assets" / "Sprites" / "Environment" / "Gates"
RAW_LOCAL = PROJECT / "Tools" / "raw_cache" / "doodle_redraw_local"
ARCHIVE_DIR = PROJECT / "Tools" / "raw_cache" / "chosen_portal_doodles"
ARCHIVE_DIR.mkdir(parents=True, exist_ok=True)
ART = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\34ede8de-2f04-458d-aff2-f4f36b3a998a")
SCRATCH = ART / "scratch"
SCRATCH.mkdir(parents=True, exist_ok=True)

HD_SCALE = 3  # 3x 高清墨线分辨率（在 1280x720 / 1920x1080 窗口下达到原生锐利度！）


def hex2rgb(h: str):
    h = h.lstrip("#")
    return tuple(int(h[i : i + 2], 16) for i in (0, 2, 4))


def archive_and_load_sources() -> dict:
    """将 5 幅冠军原稿无损裁切并永久归档至 Tools/raw_cache/chosen_portal_doodles/。"""
    sources = {}

    # 1. Elite v2 C (纯黑火焰剪影透白眼獠牙)
    src_elite = RAW_LOCAL / "elite_v2_2.png"
    dst_elite = ARCHIVE_DIR / "chosen_elite_c.png"
    if src_elite.exists():
        shutil.copy2(src_elite, dst_elite)
    sources["elite"] = Image.open(dst_elite).convert("RGB")

    # 2. Campfire B (2x2 右上象限：星冠滴蜡安详小圣母)
    src_camp = ART / "serene_madonna_sanctuary_sheet_1797254491526.jpg"
    dst_camp = ARCHIVE_DIR / "chosen_campfire_b.png"
    if src_camp.exists():
        im = Image.open(src_camp).convert("RGB")
        w, h = im.size
        im.crop((w // 2 + 8, 8, w - 8, h // 2 - 8)).save(dst_camp)
    sources["campfire"] = Image.open(dst_camp).convert("RGB")

    # 3. Oracle B (四翼圣瞳)
    src_oracle = RAW_LOCAL / "oracle_1.png"
    dst_oracle = ARCHIVE_DIR / "chosen_oracle_b.png"
    if src_oracle.exists():
        shutil.copy2(src_oracle, dst_oracle)
    sources["oracle"] = Image.open(dst_oracle).convert("RGB")

    # 4. Shop B (抱钱袋眨眼兜帽小商)
    src_shop = RAW_LOCAL / "shop_1.png"
    dst_shop = ARCHIVE_DIR / "chosen_shop_b.png"
    if src_shop.exists():
        shutil.copy2(src_shop, dst_shop)
    sources["shop"] = Image.open(dst_shop).convert("RGB")

    # 5. Combat A (2x2 左上象限：桃心眼裂纹骷髅双剑)
    src_combat = ART / "chibi_gothic_skull_crossed_swords_2x2_1797254431798.jpg"
    dst_combat = ARCHIVE_DIR / "chosen_combat_a.png"
    if src_combat.exists():
        im = Image.open(src_combat).convert("RGB")
        w, h = im.size
        im.crop((8, 8, w // 2 - 8, h // 2 - 8)).save(dst_combat)
    sources["combat"] = Image.open(dst_combat).convert("RGB")

    return sources


def extract_ink_and_cavities(img: Image.Image, kind: str):
    """
    从纯白底黑墨手稿提取：
    - ink_mask (0..1 float): 粗实干净的铁胆墨线强度（带轻度抗缩细加厚！）
    - cavity_mask (0..1 float): 内部封闭纯白区域（供精英 C 透出炽亮白眼/獠牙、圣母点亮烛火/脸颊暖晕！）
    并自动紧裁到墨迹非空外接框！
    """
    arr = np.asarray(img.convert("L"), dtype=np.float32) / 255.0
    # 轻微加深细线（3x3 最小滤波轻混合），保证缩小到门洞里纤细羽翼与睫毛依然稳健不断裂！
    thick_factor = 0.58 if kind in ("oracle", "shop") else 0.35
    eroded = grey_erosion(arr, size=(3, 3))
    arr_bold = arr * (1.0 - thick_factor) + eroded * thick_factor

    # 高纯度平滑提墨（白底 > 0.88 全透，墨线 < 0.48 实黑）
    ink = np.clip((0.88 - arr_bold) / 0.46, 0.0, 1.0)
    ink = np.power(ink, 0.85)

    # 找紧裁边界
    ys, xs = np.where(ink > 0.15)
    pad = 12
    y0, y1 = max(0, int(ys.min()) - pad), min(arr.shape[0], int(ys.max()) + pad)
    x0, x1 = max(0, int(xs.min()) - pad), min(arr.shape[1], int(xs.max()) + pad)
    ink = ink[y0:y1, x0:x1]
    raw_lum = arr[y0:y1, x0:x1]

    # 检测所有「被黑墨完全封闭的白色内腔」：从四边漫水填充外部背景，剩下非黑非外即为内腔！
    is_white = ink < 0.28
    labeled, _ = label(is_white)
    border_labels = set(
        np.concatenate([labeled[0, :], labeled[-1, :], labeled[:, 0], labeled[:, -1]]).tolist()
    )
    border_labels.discard(0)
    exterior = np.isin(labeled, list(border_labels))
    cavities = is_white & (~exterior)

    # 针对不同门型精准挑选哪些内腔需要「炽白自发光」：
    glow_fill = np.zeros_like(ink)
    H, W = ink.shape
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    ny, nx = yy / max(1.0, H - 1.0), xx / max(1.0, W - 1.0)

    if kind == "elite":
        # 精英 C：整只恶魔是纯黑火焰剪影，内部所有封闭白腔（两只邪眼 + 锯齿狂笑大嘴！）全部炽亮白金自发光！
        # 仅排除极小杂点，确保眼与嘴亮瞎全场！
        glow_fill = cavities.astype(np.float32)
        glow_fill = gaussian_filter(glow_fill, sigma=1.1)
        glow_fill = np.clip(glow_fill * 1.35, 0.0, 1.0)
    elif kind == "campfire":
        # 篝火 B：小圣母的滴蜡小烛火苗 + 顶部星芒菱形核心 + 脸颊/面庞透出一层极温柔的暖亮奶金光（零发暗！）
        # 蜡烛火苗与星芒内腔点亮，面部温和提亮 0.34，头纱与背景透出饱满暖橙门幕！
        star_and_candle = cavities & (((ny < 0.24) & (np.abs(nx - 0.5) < 0.16)) | ((ny > 0.64) & (np.abs(nx - 0.5) < 0.16)))
        face_glow = cavities & (ny >= 0.26) & (ny <= 0.66) & (np.abs(nx - 0.5) < 0.24)
        glow_fill = np.clip(star_and_candle.astype(np.float32) * 0.96 + face_glow.astype(np.float32) * 0.34, 0.0, 1.0)
    elif kind == "oracle":
        # 神谕 B：中央圣瞳虹膜/眼白高光 + 上下菱星发亮，四只天使羽翼透出极淡优雅象牙亮感！
        eye_center = cavities & (ny >= 0.30) & (ny <= 0.68) & (np.abs(nx - 0.5) < 0.18)
        wings_soft = cavities & (~eye_center)
        glow_fill = np.clip(eye_center.astype(np.float32) * 0.85 + wings_soft.astype(np.float32) * 0.28, 0.0, 1.0)
    elif kind == "shop":
        # 黑市 B：小商人的笑脸与钱袋微微提亮一点点浅青白，保证在幽青门幕里五官超清晰甜萌！
        face_and_bag = cavities & (ny >= 0.30) & (ny <= 0.85) & (np.abs(nx - 0.52) < 0.30)
        glow_fill = np.clip(face_and_bag.astype(np.float32) * 0.30, 0.0, 1.0)
    elif kind == "combat":
        # 普通战斗 A：骷髅头骨微微透出冷银苍白光泽（反衬纯黑桃心眼窝与圆眼窝！帅爆！）
        skull_cavity = cavities & (ny >= 0.20) & (ny <= 0.72) & (np.abs(nx - 0.5) < 0.28)
        glow_fill = np.clip(skull_cavity.astype(np.float32) * 0.44, 0.0, 1.0)

    return ink, glow_fill


def deform_frame(arr: np.ndarray, kind: str, f: int) -> np.ndarray:
    """为高精手绘手稿注入 3 帧灵动活体微动效（火焰扭动 / 羽翼轻扇 / 圣洁呼吸 / 沸腾墨线！）。"""
    H, W = arr.shape
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    ny = yy / max(1.0, H - 1.0)
    nx = xx / max(1.0, W - 1.0)

    phase = (0.0, 1.0, -0.85)[f]
    phase2 = (-0.7, 0.6, 1.0)[f]
    dx = np.zeros_like(xx)
    dy = np.zeros_like(yy)

    if kind == "elite":
        # 火焰顶部剧烈左右摇曳 + 整体坏笑微胀缩！
        flame_env = np.power(np.clip(1.0 - ny * 1.05, 0.0, 1.0), 1.35)
        dx += np.sin(ny * 10.0 + phase * 2.2) * (W * 0.028) * flame_env
        dy += np.cos(nx * 9.0 + phase2 * 1.8) * (H * 0.016) * flame_env
        # 轻微狂笑脉冲缩放
        sc = (1.0, 0.965, 1.02)[f]
        dx += (xx - W * 0.5) * (sc - 1.0)
        dy += (yy - H * 0.56) * (sc - 1.0)
    elif kind == "campfire":
        # 安详柔和上下微浮 + 底部烛苗轻微摇曳 + 极轻微手绘纸面呼吸
        dy += phase * (H * 0.010)
        candle_env = np.clip((ny - 0.65) / 0.25, 0.0, 1.0) * np.exp(-((nx - 0.5) / 0.14) ** 2)
        dx += phase2 * (W * 0.022) * candle_env
    elif kind == "oracle":
        # 左右四翼优雅扑扇 + 圣瞳居中稳重呼吸！
        wing_env = np.clip((np.abs(nx - 0.5) - 0.14) / 0.32, 0.0, 1.0)
        dy += phase * (H * 0.026) * wing_env
        dx += np.sign(nx - 0.5) * phase2 * (W * 0.010) * wing_env
    elif kind == "shop":
        # 俏皮欢快微微歪头 + 轻跳
        ang = phase * 0.032
        cx, cy = W * 0.5, H * 0.55
        rx, ry = xx - cx, yy - cy
        dx += (rx * math.cos(ang) - ry * math.sin(ang)) - rx
        dy += (rx * math.sin(ang) + ry * math.cos(ang)) - ry + phase2 * (H * 0.010)
    else:  # combat
        # 经典手绘微颤沸腾 + 微微压迫起伏
        dx += np.sin(ny * 8.0 + f * 2.1) * (W * 0.008)
        dy += phase * (H * 0.012)

    return map_coordinates(arr, [yy + dy, xx + dx], order=1, mode="constant", cval=0.0)


def bake_one_door(kind: str, raw_img: Image.Image):
    pm_path = GATES_DIR / f"gate_{kind}_portal_mask.png"
    pm_low = np.asarray(Image.open(pm_path).convert("L"))
    gh, gw = pm_low.shape

    # 将门洞遮罩无损放大 3x 并向内缩 3px，确保 HD 简笔画严丝合缝位于门洞内侧绝不压石框！
    HD_W, HD_H = gw * HD_SCALE, gh * HD_SCALE
    pm_hd = np.asarray(
        Image.fromarray(pm_low, mode="L").resize((HD_W, HD_H), Image.Resampling.NEAREST)
    ) > 128
    pm_safe = binary_erosion(pm_hd, iterations=3)

    # 求门洞可用区域中心与有效宽高
    ys, xs = np.where(pm_safe)
    ax0, ax1 = int(xs.min()), int(xs.max())
    ay0, ay1 = int(ys.min()), int(ys.max())
    arch_w = ax1 - ax0
    arch_h = ay1 - ay0
    arch_cx = (ax0 + ax1) * 0.5
    arch_cy = ay0 + arch_h * (0.52 if kind != "campfire" else 0.54)

    ink_crop, glow_crop = extract_ink_and_cavities(raw_img, kind)
    ch, cw = ink_crop.shape

    # 按门洞大小等比缩放（饱满舒展、一眼抓睛，又给四周留出饱满发光红/金/苍白门幕呼吸边！）
    fill_w_ratio = 0.88 if kind in ("oracle", "combat") else 0.84
    fill_h_ratio = 0.78 if kind == "oracle" else 0.76
    scale = min((arch_w * fill_w_ratio) / cw, (arch_h * fill_h_ratio) / ch)
    tw = max(8, int(round(cw * scale)))
    th = max(8, int(round(ch * scale)))

    # 主题亮晕色板
    RIM_COLS = {
        "elite":    hex2rgb("#ffcf86"),
        "campfire": hex2rgb("#fff3c2"),
        "oracle":   hex2rgb("#fffbe0"),
        "shop":     hex2rgb("#c7fff6"),
        "combat":   hex2rgb("#dceeff"),
    }
    rim_rgb = np.array(RIM_COLS[kind], dtype=np.float32)
    ink_rgb = np.array([18.0, 9.0, 11.0], dtype=np.float32)
    hot_rgb = np.array([255.0, 250.0, 232.0], dtype=np.float32)

    strip = Image.new("RGBA", (HD_W * 3, HD_H), (0, 0, 0, 0))
    f1_preview = None

    for f in range(3):
        ink_f = deform_frame(ink_crop, kind, f)
        glow_f = deform_frame(glow_crop, kind, f)

        # 高质量 LANCZOS 缩放到 HD 门洞目标尺寸（3x 分辨率下睫毛、羽毛、锯齿清晰无比！）
        ink_rs = np.asarray(
            Image.fromarray(np.clip(ink_f * 255.0, 0, 255).astype(np.uint8), mode="L")
            .resize((tw, th), Image.Resampling.LANCZOS),
            dtype=np.float32,
        ) / 255.0
        glow_rs = np.asarray(
            Image.fromarray(np.clip(glow_f * 255.0, 0, 255).astype(np.uint8), mode="L")
            .resize((tw, th), Image.Resampling.LANCZOS),
            dtype=np.float32,
        ) / 255.0

        # 轻拉对比曲线让手绘墨线更干脆利落
        ink_rs = np.clip((ink_rs - 0.08) / 0.68, 0.0, 1.0)

        # 放入完整 HD 门画布居中位置
        full_ink = np.zeros((HD_H, HD_W), dtype=np.float32)
        full_glow = np.zeros((HD_H, HD_W), dtype=np.float32)
        px0 = int(round(arch_cx - tw * 0.5))
        py0 = int(round(arch_cy - th * 0.5))
        sx0, sy0 = max(0, -px0), max(0, -py0)
        dx0, dy0 = max(0, px0), max(0, py0)
        cw_eff = min(tw - sx0, HD_W - dx0)
        ch_eff = min(th - sy0, HD_H - dy0)
        full_ink[dy0 : dy0 + ch_eff, dx0 : dx0 + cw_eff] = ink_rs[sy0 : sy0 + ch_eff, sx0 : sx0 + cw_eff]
        full_glow[dy0 : dy0 + ch_eff, dx0 : dx0 + cw_eff] = glow_rs[sy0 : sy0 + ch_eff, sx0 : sx0 + cw_eff]

        # 极细外发光描边晕（把黑色轮廓从鲜红/暖金背景中立体托出，宛如活体彩窗！）
        rim_halo = gaussian_filter(full_ink, sigma=2.1) * (0.48 if kind == "elite" else 0.34)
        eye_bloom = gaussian_filter(full_glow, sigma=2.4) * (0.62 if kind == "elite" else 0.30)

        out_rgb = np.zeros((HD_H, HD_W, 3), dtype=np.float32)
        out_a = np.zeros((HD_H, HD_W), dtype=np.float32)

        def comp(c_rgb, a_m):
            nonlocal out_rgb, out_a
            na = np.clip(a_m + out_a * (1.0 - a_m), 0.0, 1.0)
            sf = np.maximum(na, 1e-5)
            out_rgb = (c_rgb * a_m[:, :, None] + out_rgb * out_a[:, :, None] * (1.0 - a_m[:, :, None])) / sf[:, :, None]
            out_a = na

        # 1. 外亮晕
        comp(rim_rgb[None, None, :], np.clip(rim_halo + eye_bloom, 0.0, 0.90))
        # 2. 内腔暖白/炽亮高光填充（精英 C 的眼与狂笑獠牙、圣母烛火与面庞、骷髅头骨！）
        comp(hot_rgb[None, None, :], np.clip(full_glow, 0.0, 0.98))
        # 3. 浓黑沾水羽笔手绘主线条！
        comp(ink_rgb[None, None, :], np.clip(full_ink * 0.97, 0.0, 1.0))

        # 严格裁切于尖拱门洞之内
        out_a = np.where(pm_safe, out_a, 0.0)
        rgba = np.dstack([np.clip(out_rgb, 0, 255).astype(np.uint8), np.clip(out_a * 255.0, 0, 255).astype(np.uint8)])
        frame_img = Image.fromarray(rgba, mode="RGBA")
        strip.paste(frame_img, (f * HD_W, 0))
        if f == 1:
            f1_preview = frame_img

    out_strip = GATES_DIR / f"gate_{kind}_apparition_3f.png"
    strip.save(out_strip)
    print(f"Baked HD 3-frame apparition -> {out_strip.name} ({strip.size[0]}x{strip.size[1]})")
    return f1_preview


def build_5_winners_preview(previews: dict):
    """生成 5 座升级大门的 3x HD 实装效果对比图供肉眼验收！"""
    GATE_COLORS = {
        "elite":    ("#940810", "#ff242c"),
        "campfire": ("#c9440e", "#ff8f26"),
        "oracle":   ("#c99018", "#ffe270"),
        "shop":     ("#0f7075", "#32d6c8"),
        "combat":   ("#386bb8", "#72b4f5"),
    }
    order = ["elite", "campfire", "oracle", "shop", "combat"]
    CW, CH = 340, 340
    sheet = Image.new("RGB", (CW * len(order), CH), (16, 13, 24))
    for i, kind in enumerate(order):
        gate = Image.open(GATES_DIR / f"gate_{kind}.png").convert("RGBA")
        em = Image.open(GATES_DIR / f"gate_{kind}_emissive.png").convert("RGBA")
        pm = np.asarray(Image.open(GATES_DIR / f"gate_{kind}_portal_mask.png").convert("L"))
        gw, gh = gate.size
        HD_W, HD_H = gw * HD_SCALE, gh * HD_SCALE

        c_lo, c_mid = GATE_COLORS[kind]
        gl_lo = np.array(hex2rgb(c_lo), dtype=np.float32)
        gl_mid = np.array(hex2rgb(c_mid), dtype=np.float32)
        py_g, px_g = np.mgrid[0:gh, 0:gw].astype(np.float32)
        radial = np.clip(1.0 - np.hypot((px_g - gw * 0.5) / (gw * 0.27), (py_g - gh * 0.62) / (gh * 0.36)), 0.0, 1.0)
        p_rgba = np.zeros((gh, gw, 4), dtype=np.uint8)
        p_col = gl_lo * (1.0 - radial[:, :, None] * 0.80) + gl_mid * (radial[:, :, None] * 0.80)
        p_rgba[:, :, :3] = np.clip(p_col * 0.88, 0, 255).astype(np.uint8)
        p_rgba[:, :, 3] = ((pm > 128).astype(np.float32) * 250).astype(np.uint8)

        comp = Image.new("RGBA", (HD_W, HD_H), (16, 13, 24, 255))
        comp.alpha_composite(Image.fromarray(p_rgba, mode="RGBA").resize((HD_W, HD_H), Image.Resampling.NEAREST))
        comp.alpha_composite(previews[kind])
        comp.alpha_composite(gate.resize((HD_W, HD_H), Image.Resampling.NEAREST))
        comp.alpha_composite(em.resize((HD_W, HD_H), Image.Resampling.NEAREST))

        # 贴进 340x340 展格居中
        px = i * CW + (CW - HD_W) // 2
        py = (CH - HD_H) // 2
        sheet.paste(comp.convert("RGB"), (px, py))

    out = SCRATCH / "chosen_5_gates_hd_preview.png"
    sheet.save(out)
    print(f"Saved 5-winners HD preview -> {out}")


if __name__ == "__main__":
    srcs = archive_and_load_sources()
    previews = {}
    for k, img in srcs.items():
        previews[k] = bake_one_door(k, img)
    build_5_winners_preview(previews)
