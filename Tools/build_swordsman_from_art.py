"""
EmberDown 第二角色「剑士 (swordsman)」32-bit 像素精灵工坊 v2（正式成品）
输入：Tools/raw_cache/raw_swordsman.png (1440x1440 纯绿幕全身体立绘)
输出：
  - Assets/Sprites/Player/Showcase/swordsman_idle6_sheet.png (576x96, 6 帧呼吸 + 星光披风飘动 + 剑刃寒光)
  - Assets/Sprites/UI/icon_char_swordsman.png (36x36, 选人界面高精像素头像，对标 icon_hero_avatar.png)
  - Tools/raw_cache/swordsman_idle6_preview.png (6 帧放大 4x 预览条)
  - Tools/raw_cache/swordsman_vs_ash_scale.png (剑士 vs 灰烬同屏身高与风格对比图)
"""

import math
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
RAW_IMG = ROOT / "Tools" / "raw_cache" / "raw_swordsman.png"
ASH_IDLE = ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle6.png"
SHOWCASE_DIR = ROOT / "Assets" / "Sprites" / "Player" / "Showcase"
UI_DIR = ROOT / "Assets" / "Sprites" / "UI"
PREVIEW_DIR = ROOT / "Tools" / "raw_cache"

SHOWCASE_DIR.mkdir(parents=True, exist_ok=True)
UI_DIR.mkdir(parents=True, exist_ok=True)
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

W, H = 96, 96
FOOT_Y = 90
OUTLINE_DARK = (18, 14, 28, 255)


def matte_green_screen(im: Image.Image) -> Image.Image:
    """从纯平黄绿幕精准抠图，100% 保护青蓝色星光披风与苍白绷带。"""
    arr = np.array(im.convert("RGBA"), dtype=np.float32)
    h, w, _ = arr.shape
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    corners = np.array([arr[4, 4, :3], arr[4, w - 5, :3], arr[h - 5, 4, :3], arr[h - 5, w - 5, :3]])
    bg_rgb = corners.mean(axis=0)
    dist = np.sqrt((r - bg_rgb[0]) ** 2 + (g - bg_rgb[1]) ** 2 + (b - bg_rgb[2]) ** 2)

    is_lime = (dist < 78.0) | (((g - b) > 72.0) & ((r - b) > 36.0) & (g > r + 14.0) & (g > 125.0))

    bg_mask = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if is_lime[0, x]:
            bg_mask[0, x] = True
            q.append((0, x))
        if is_lime[h - 1, x]:
            bg_mask[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if is_lime[y, 0] and not bg_mask[y, 0]:
            bg_mask[y, 0] = True
            q.append((y, 0))
        if is_lime[y, w - 1] and not bg_mask[y, w - 1]:
            bg_mask[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg_mask[ny, nx] and is_lime[ny, nx]:
                bg_mask[ny, nx] = True
                q.append((ny, nx))

    inner_holes = (~bg_mask) & (dist < 42.0) & ((g - b) > 105.0)
    bg_mask |= inner_holes

    out = arr.copy()
    out[bg_mask, 3] = 0.0

    # 3px 边缘去溢绿
    fg = out[:, :, 3] > 128
    near_bg = np.zeros_like(fg)
    for dy in range(-3, 4):
        for dx in range(-3, 4):
            if dx == 0 and dy == 0:
                continue
            near_bg |= np.roll(np.roll(~fg, dy, axis=0), dx, axis=1)
    edge = fg & near_bg
    green_fringe = edge & ((g - b) > 55.0) & (g > r + 10.0)
    out[green_fringe, 3] = 0.0

    fg2 = out[:, :, 3] > 128
    near_bg2 = np.zeros_like(fg2)
    for dy in (-2, -1, 0, 1, 2):
        for dx in (-2, -1, 0, 1, 2):
            if dx == 0 and dy == 0:
                continue
            near_bg2 |= np.roll(np.roll(~fg2, dy, axis=0), dx, axis=1)
    edge2 = fg2 & near_bg2
    spill = edge2 & (out[:, :, 1] > np.maximum(out[:, :, 0], out[:, :, 2]) + 4.0) & (out[:, :, 2] < 130.0)
    out[spill, 1] = np.maximum(out[spill, 0], out[spill, 2])

    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")


def polish_base_pixels(base: Image.Image) -> Image.Image:
    """32-bit 像素精修：拉直锐化水平冷银长剑、轻微增强绷带与肤色立体对比、保留星海披风纯度。"""
    arr = np.array(base.convert("RGBA"), dtype=np.float32)
    a = arr[:, :, 3] > 128

    # 1. 柔和校准过白高光（肤色与绷带稍微降 6% 过曝，更好融入暗黑哥特墓道光影，与灰烬同屏更协调）
    lum = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
    is_pale = a & (lum > 150) & (np.abs(arr[:, :, 0] - arr[:, :, 2]) < 65)
    arr[is_pale, :3] *= 0.94
    mid_pale = is_pale & (lum < 215)
    arr[mid_pale, :3] *= 0.93

    # 2. 清理并手绘锐化向右伸出的水平冷银长剑剑刃 (x=59..86, y=31..34)
    # 先清掉剑身上方游离噪点
    arr[30:36, 61:88] = [0, 0, 0, 0]
    for x in range(60, 86):
        t = (x - 60) / 25.0
        # 剑脊高光 (y=32) + 剑腹冷钢 (y=33)
        hi_col = np.array([225 + 24 * t, 234 + 18 * t, 248, 255], dtype=np.float32)
        lo_col = np.array([128 + 30 * t, 146 + 26 * t, 174 + 20 * t, 255], dtype=np.float32)
        if x < 84:
            arr[32, x] = hi_col
            arr[33, x] = lo_col
        elif x == 84:
            arr[32, x] = [242, 248, 255, 255]
            arr[33, x] = [178, 198, 224, 255]
        else:
            # 锋利剑尖
            arr[32, x] = [248, 252, 255, 255]

    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")

    # 3. 补 1px 精致暗紫黑像素外描边（仅围绕偏亮轮廓，让暗夜场景下轮廓利落）
    carr = np.array(out)
    fa = carr[:, :, 3] > 128
    outline = np.zeros_like(fa)
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        outline |= (~fa) & np.roll(np.roll(fa, dy, axis=0), dx, axis=1)
    outline[0, :] = outline[-1, :] = outline[:, 0] = outline[:, -1] = False

    clum = 0.299 * carr[:, :, 0] + 0.587 * carr[:, :, 1] + 0.114 * carr[:, :, 2]
    bright_fg = fa & (clum > 68)
    bright_adj = np.zeros_like(fa)
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        bright_adj |= np.roll(np.roll(bright_fg, dy, axis=0), dx, axis=1)
    carr[outline & bright_adj] = OUTLINE_DARK
    return Image.fromarray(carr, "RGBA")


def build_base_sprite(clean_hi: Image.Image) -> Image.Image:
    bbox = clean_hi.getbbox()
    cropped = clean_hi.crop(bbox)
    cw, ch = cropped.size

    scale = min(76.0 / ch, 90.0 / cw)
    tw = max(1, int(round(cw * scale)))
    th = max(1, int(round(ch * scale)))

    small = cropped.resize((tw, th), Image.Resampling.BOX)
    sarr = np.array(small)
    mask = sarr[:, :, 3] >= 120
    sarr[~mask] = [0, 0, 0, 0]
    sarr[mask, 3] = 255

    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = (W - tw) // 2 + 1
    py = FOOT_Y - th + 1
    part = Image.fromarray(sarr, "RGBA")
    canvas.paste(part, (px, py), part)
    return polish_base_pixels(canvas)


def build_idle_6frames(base: Image.Image) -> Image.Image:
    """
    生成 6 帧 32-bit 待机动画 (576x96)：
    - 星光左翼披风柔和波浪飘动（肩部锚定零断裂）+ 细碎星芒闪烁
    - 下盘双腿牢牢钉死 y=90 地面
    - 上半身、羊骨帽兜与横举银剑做 1px 沉稳呼吸起伏（腰部平滑衔接零断缝）
    - 水平银剑刃面上划过一道凌厉冷银寒光
    """
    barr = np.array(base.convert("RGBA"))
    ba = barr[:, :, 3] > 128
    r, g, b = barr[:, :, 0].astype(np.int16), barr[:, :, 1].astype(np.int16), barr[:, :, 2].astype(np.int16)

    # 识别披风左翼蓝青色区域（仅 x <= 44 且偏蓝/青暗披风，或披风外围描边）
    Y, X = np.ogrid[:H, :W]
    is_blue_cloak = ba & (X <= 46) & (Y >= 34) & (Y <= 74) & ((b - r) > 12)
    # 扩 1px 吸纳披风边缘描边与银色上沿
    cloak_mask = is_blue_cloak.copy()
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        cloak_mask |= ba & (X <= 43) & (Y >= 34) & (Y <= 74) & np.roll(np.roll(is_blue_cloak, dy, axis=0), dx, axis=1)
    # 同时纳入最左侧肩披风灰蓝布条 (x <= 34, y 34..39)
    cloak_mask |= ba & (X <= 34) & (Y >= 34) & (Y <= 42)
    # 严格排除左臂皮肤 (x 33..46, y 32..39 偏红粉)
    is_skin_arm = (r - b) > 10
    cloak_mask &= ~is_skin_arm

    body_mask = ba & (~cloak_mask)

    # 固定在星光披风内的 9 颗闪烁星尘坐标（相对于披风位移）
    star_points = [
        (21, 45, 0), (27, 42, 2), (34, 48, 4),
        (19, 53, 1), (26, 56, 3), (32, 60, 5),
        (23, 64, 2), (37, 52, 0), (15, 58, 4),
    ]

    sheet = Image.new("RGBA", (W * 6, H), (0, 0, 0, 0))
    breath_dy = [0, 0, -1, -1, 0, 0]

    for fi in range(6):
        phase = fi * (math.tau / 6.0)
        dy_up = breath_dy[fi]
        frame = np.zeros((H, W, 4), dtype=np.uint8)

        # 1. 渲染飘动星光披风（按距离肩部 x=42 的远近渐增柔和波浪，肩部 0 位移永不断裂！）
        cloak_src = np.zeros_like(barr)
        cloak_src[cloak_mask] = barr[cloak_mask]

        for y in range(33, 75):
            for x in range(8, 47):
                if cloak_src[y, x, 3] == 0:
                    continue
                # 越往左/越往下摆动幅度越大；纵向呼吸连续过渡，绝无阶梯断层
                flex = max(0.0, (42.0 - x) / 30.0) * (0.45 + 0.55 * max(0.0, (y - 34.0) / 36.0))
                wx = int(round(math.sin(phase + y * 0.14) * 1.45 * flex))
                breath_pull = dy_up * max(0.0, 1.0 - max(0.0, y - 34.0) / 22.0)
                wy = int(round(math.cos(phase + x * 0.18) * 1.15 * flex + breath_pull))
                nx, ny = x + wx, y + wy
                if 0 <= nx < W and 0 <= ny < H:
                    frame[ny, nx] = cloak_src[y, x]

        # 双向修补披风波浪/呼吸可能产生的任意 1px 孤立小孔（横向 + 纵向零裂纹！）
        for y in range(34, 74):
            for x in range(10, 46):
                if frame[y, x, 3] == 0:
                    if frame[y, x - 1, 3] > 128 and frame[y, x + 1, 3] > 128:
                        frame[y, x] = frame[y, x - 1]
                    elif frame[y - 1, x, 3] > 128 and frame[y + 1, x, 3] > 128:
                        frame[y, x] = frame[y - 1, x]

        # 星光披风内细碎星芒闪烁
        for sx, sy, sp in star_points:
            flex = max(0.0, (42.0 - sx) / 30.0) * (0.45 + 0.55 * max(0.0, (sy - 34.0) / 36.0))
            wx = int(round(math.sin(phase + sy * 0.14) * 1.45 * flex))
            wy = int(round(math.cos(phase + sx * 0.18) * 1.15 * flex))
            px, py = sx + wx, sy + wy
            if 1 <= px < W - 1 and 1 <= py < H - 1 and frame[py, px, 3] > 128:
                tw = (fi + sp) % 6
                if tw == 0:
                    frame[py, px] = [248, 253, 255, 255]
                    if frame[py, px - 1, 3] > 128:
                        frame[py, px - 1] = [156, 232, 255, 255]
                    if frame[py, px + 1, 3] > 128:
                        frame[py, px + 1] = [156, 232, 255, 255]
                elif tw in (1, 5):
                    frame[py, px] = [196, 240, 255, 255]

        # 2. 渲染稳固下盘 (y >= 49)，脚底钉死 y=90
        lower_mask = body_mask & (Y >= 49)
        frame[lower_mask] = barr[lower_mask]

        # 3. 渲染上半身 + 羊骨帽兜 + 水平银剑 (y <= 50)，叠加 1px 呼吸起伏
        upper_mask = body_mask & (Y <= 50)
        ys, xs = np.where(upper_mask)
        for y, x in zip(ys, xs):
            ny = y + dy_up
            if 0 <= ny < H:
                frame[ny, x] = barr[y, x]

        # 当 dy_up == -1 时，确保腰线 y=50 无任何 1px 透明缝隙（借用 y=49 像素无缝填充）
        if dy_up == -1:
            for x in range(36, 62):
                if frame[50, x, 3] == 0 and frame[49, x, 3] > 128 and frame[51, x, 3] > 128:
                    frame[50, x] = frame[49, x]

        # 4. 水平银剑冷光扫过效果（第 1~4 帧从护手掠向剑尖）
        glint_xs = {1: 63, 2: 70, 3: 77, 4: 83}
        if fi in glint_xs:
            gx = glint_xs[fi]
            gy = 32 + dy_up
            for dx in (-1, 0, 1):
                if 60 <= gx + dx <= 85:
                    frame[gy, gx + dx] = [255, 255, 255, 255]
                    if dx == 0 and gy + 1 < H and frame[gy + 1, gx, 3] > 128:
                        frame[gy + 1, gx] = [228, 246, 255, 255]

        sheet.paste(Image.fromarray(frame, "RGBA"), (fi * W, 0))

    return sheet


def build_portrait_icon(clean_hi: Image.Image) -> Image.Image:
    """制作 36x36 选人头像 icon_char_swordsman.png（对标 icon_hero_avatar.png 的精致斜面边框 + 朝右特写）。"""
    # 先定位高精透明原图的有效区域，裁切头部（含羊骨帽兜 + 弯角 + 黑发 + 红唇下颌 + 蓝星披风领口）
    x0, y0, x1, y1 = clean_hi.getbbox()
    cw, ch = x1 - x0, y1 - y0
    # 更饱满的头部特写构图（对标 icon_hero_avatar.png 的大头肩比例）
    cx0 = int(x0 + cw * 0.27)
    cy0 = int(y0 - ch * 0.01)
    cx1 = int(x0 + cw * 0.68)
    cy1 = int(y0 + ch * 0.40)
    head_crop = clean_hi.crop((max(0, cx0), max(0, cy0), min(clean_hi.width, cx1), min(clean_hi.height, cy1)))

    # 36x36 画布（内部净区 30x30，外圈 3px 斜面边框对标 icon_hero_avatar.png）
    icon = Image.new("RGBA", (36, 36), (0, 0, 0, 0))
    draw = ImageDraw.Draw(icon)

    # 深邃星夜渐变底色
    for y in range(2, 34):
        t = (y - 2) / 31.0
        col = (
            int(16 + 10 * t),
            int(14 + 22 * t),
            int(34 + 44 * t),
            255,
        )
        draw.line([(2, y), (33, y)], fill=col)

    # 背景细碎星点
    for sx, sy, sc in ((6, 8, (150, 225, 255, 210)), (29, 7, (230, 248, 255, 220)), (7, 24, (86, 182, 255, 180)), (30, 26, (120, 200, 255, 170))):
        draw.point((sx, sy), fill=sc)

    # 将高精头部缩放到 32x32 居中偏下贴入
    head_small = head_crop.resize((32, 32), Image.Resampling.LANCZOS)
    harr = np.array(head_small)
    # 保持干净锐利像素感
    harr[harr[:, :, 3] < 105] = [0, 0, 0, 0]
    harr[harr[:, :, 3] >= 105, 3] = 255
    head_pix = Image.fromarray(harr, "RGBA")
    icon.paste(head_pix, (2, 3), head_pix)

    # 精致哥特斜面星银蓝边框（对标 icon_hero_avatar.png 的 3px 倒角结构 + 顶角铆钉）
    outer = (10, 8, 18, 255)
    rim_hi = (118, 204, 255, 255)
    rim_mid = (58, 126, 204, 255)
    rim_lo = (26, 46, 88, 255)
    inner_dk = (14, 12, 26, 255)

    # 外圈 1px 黑边（四角各削 1px 成八角圆润感）
    draw.line([(2, 0), (33, 0)], fill=outer)
    draw.line([(2, 35), (33, 35)], fill=outer)
    draw.line([(0, 2), (0, 33)], fill=outer)
    draw.line([(35, 2), (35, 33)], fill=outer)
    for pt in ((1, 1), (34, 1), (1, 34), (34, 34)):
        draw.point(pt, fill=outer)

    # 第 2 圈金属光泽斜面框
    draw.line([(2, 1), (33, 1)], fill=rim_hi)
    draw.line([(1, 2), (1, 33)], fill=rim_mid)
    draw.line([(34, 2), (34, 33)], fill=rim_lo)
    draw.line([(2, 34), (33, 34)], fill=rim_lo)

    # 第 3 圈内收暗槽
    draw.rectangle([2, 2, 33, 33], outline=inner_dk)

    # 顶角星光小铆钉（呼应灰烬头像的铜铆钉）
    for rx, ry in ((4, 4), (31, 4)):
        draw.point((rx, ry), fill=(215, 245, 255, 255))
        draw.point((rx + 1, ry + 1), fill=(46, 98, 168, 255))

    return icon


def save_previews(sheet: Image.Image, icon: Image.Image) -> None:
    # 1. 6 帧 4x 预览条
    bg_strip = Image.new("RGBA", (W * 6 * 4, H * 4), (20, 14, 30, 255))
    big_sheet = sheet.resize((W * 6 * 4, H * 4), Image.Resampling.NEAREST)
    bg_strip.paste(big_sheet, (0, 0), big_sheet)
    bg_strip.save(PREVIEW_DIR / "swordsman_idle6_preview.png")

    # 2. 剑士 vs 灰烬同屏身高对比 + 新头像 4x 预览
    comp = Image.new("RGBA", (96 * 2 * 4 + 160, 96 * 4), (20, 14, 30, 255))
    if ASH_IDLE.exists():
        ash_f0 = Image.open(ASH_IDLE).convert("RGBA").crop((0, 0, 96, 96))
        ash_big = ash_f0.resize((96 * 4, 96 * 4), Image.Resampling.NEAREST)
        comp.paste(ash_big, (0, 0), ash_big)
    sw_f0 = sheet.crop((0, 0, 96, 96))
    sw_big = sw_f0.resize((96 * 4, 96 * 4), Image.Resampling.NEAREST)
    comp.paste(sw_big, (96 * 4, 0), sw_big)

    # 右侧附上 3x 放大的新头像
    icon_big = icon.resize((36 * 3, 36 * 3), Image.Resampling.NEAREST)
    comp.paste(icon_big, (96 * 2 * 4 + 26, 130), icon_big)

    # 标出地面线 y=90
    draw = ImageDraw.Draw(comp)
    draw.line([(0, 90 * 4), (96 * 2 * 4, 90 * 4)], fill=(255, 110, 90, 140), width=2)
    comp.save(PREVIEW_DIR / "swordsman_vs_ash_scale.png")


if __name__ == "__main__":
    raw = Image.open(RAW_IMG)
    clean_hi = matte_green_screen(raw)
    base = build_base_sprite(clean_hi)
    sheet = build_idle_6frames(base)
    icon = build_portrait_icon(clean_hi)

    sheet.save(SHOWCASE_DIR / "swordsman_idle6_sheet.png")
    icon.save(UI_DIR / "icon_char_swordsman.png")
    save_previews(sheet, icon)
    print("Done! Saved swordsman_idle6_sheet.png (576x96) & icon_char_swordsman.png (36x36)")
