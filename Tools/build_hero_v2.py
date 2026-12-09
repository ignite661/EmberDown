"""
EmberDown 自机（Ember Hunter）32-bit 混合分层像素动画工坊 v2：
- 从主美高清透明底定妆照中精准拆件（兜帽头、战术胸甲、持枪手臂、系带军靴、金属护膝），锁定 100% 顶级 32-bit 颜值
- 8 帧标准奔跑循环（13 FPS）：重心上下起伏 + 身体冲刺前倾 + 头部稳视 + 持枪手臂滞后缓冲 + 关节弯曲双腿 + 行波猩红围巾 + 余烬火星 + 滞后翻飞风衣摆 + 落地尘烟
- 6 帧动态待机循环（8 FPS）：细腻胸腔呼吸 + 滞后持枪微动 + 护目镜余烬流光 + 舒缓行波围巾 + 微风风衣摆
- 导出独立各图层 PNG 供 Aseprite Lua 脚本自动打包成真正的多图层多帧 .aseprite 工程 + 4x 高清 GIF 预览
"""

import json
import math
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
RAW_IDLE = ROOT / "Tools" / "raw_cache" / "raw_hero_idle_qwen.png"
OUT_DIR = ROOT / "Assets" / "Sprites" / "Player" / "Showcase"
LAYERS_TMP = ROOT / "Tools" / "raw_cache" / "hero_v2_layers"
ASEPRITE_EXE = r"D:\Pixel\Aseprite\Aseprite\aseprite.exe"
PACK_LUA = ROOT / "Tools" / "pack_multilayer.lua"

# 逻辑画布尺寸（96x96 精致 32-bit 像素，角色高约 74px，脚底基线在 y=90）
CANVAS_W = 96
CANVAS_H = 96
GROUND_Y = 90.0

# 从定妆照严格匹配的暗黑余烬 32-bit 调色板
COL_OUTLINE = (16, 13, 22, 255)
COL_SCARF_DARK = (96, 23, 28, 255)
COL_SCARF_MID = (158, 34, 38, 255)
COL_SCARF_LIGHT = (196, 52, 42, 255)
COL_EMBER_ORANGE = (228, 102, 32, 255)
COL_EMBER_GOLD = (248, 186, 56, 255)
COL_COAT_INNER = (22, 27, 36, 255)
COL_COAT_DARK = (33, 42, 54, 255)
COL_COAT_MID = (48, 60, 74, 255)
COL_COAT_HIGH = (72, 88, 106, 255)
COL_PANT_DARK = (21, 27, 37, 255)
COL_PANT_MID = (31, 40, 54, 255)
COL_PANT_HIGH = (46, 58, 76, 255)
COL_STRAP = (18, 17, 22, 255)
COL_DUST = (168, 178, 196, 210)


def hard_alpha(img: Image.Image, thresh: int = 120) -> Image.Image:
    arr = np.array(img.convert("RGBA"))
    mask = arr[:, :, 3] >= thresh
    arr[~mask] = [0, 0, 0, 0]
    arr[mask, 3] = 255
    return Image.fromarray(arr, "RGBA")


def darken_image(img: Image.Image, factor: float = 0.76) -> Image.Image:
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    mask = arr[:, :, 3] > 0
    arr[mask, 0] *= factor
    arr[mask, 1] *= factor
    arr[mask, 2] *= factor
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")


def add_pixel_outline(img: Image.Image, color=COL_OUTLINE) -> Image.Image:
    """给局部手绘层补上干净的 1px 锐利像素黑描边。"""
    arr = np.array(img.convert("RGBA"))
    alpha = arr[:, :, 3] > 128
    h, w = alpha.shape
    dilated = alpha.copy()
    dilated[1:, :] |= alpha[:-1, :]
    dilated[:-1, :] |= alpha[1:, :]
    dilated[:, 1:] |= alpha[:, :-1]
    dilated[:, :-1] |= alpha[:, 1:]
    border = dilated & (~alpha)
    out = arr.copy()
    out[border] = color
    return Image.fromarray(out, "RGBA")


def polygon_mask(size, poly):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).polygon(poly, fill=255)
    return m


def extract_masked_part(src: Image.Image, poly) -> Image.Image:
    mask = polygon_mask(src.size, poly)
    out = Image.new("RGBA", src.size, (0, 0, 0, 0))
    out.paste(src, (0, 0), mask)
    return out


def extract_parts(raw: Image.Image):
    """
    从 1024x1024 透明底定妆照精准切出高精部件，同时保存其原图参考枢轴坐标。
    原图比例：人物身高约 865px，映射到 74px 高 -> 缩放倍率 scale ≈ 0.0855
    """
    # 1. 头部（兜帽 + 发光护目镜 + 颈部红围巾圈）
    head_poly = [
        (385, 90), (595, 90), (595, 255),
        (560, 275), (440, 268), (380, 250), (370, 200),
    ]
    head = extract_masked_part(raw, head_poly)

    # 2. 上半身躯干（胸甲、腰带、腰包、内衬衣领；剔除飘带与向右伸出的持枪前臂）
    torso_poly = [
        (388, 240), (578, 240), (595, 315), (602, 435), (618, 525),
        (575, 558), (455, 558), (370, 520), (368, 430), (382, 315),
    ]
    torso = extract_masked_part(raw, torso_poly)

    # 3. 持枪双臂 + 金属肩甲 + 消音战术手枪（完整独立武器层）
    arm_gun_poly = [
        (382, 255), (470, 250), (565, 268), (685, 255),
        (700, 205), (968, 205), (968, 305), (780, 315),
        (755, 370), (655, 425), (565, 395), (505, 345),
        (430, 338), (376, 315),
    ]
    arm_gun = extract_masked_part(raw, arm_gun_poly)

    # 4. 整只高帮系带军靴（从原画右脚提取，带鞋带与鞋底锯齿纹理）
    boot_poly = [
        (522, 764), (620, 764), (632, 855), (696, 882),
        (696, 962), (522, 962),
    ]
    boot = extract_masked_part(raw, boot_poly)

    # 5. 金属圆护膝
    knee_poly = [
        (562, 660), (638, 660), (638, 742), (562, 742),
    ]
    knee = extract_masked_part(raw, knee_poly)

    # 6. 原画双腿站立底层（精准切除左侧风衣下摆，只保留双腿+战靴，与独立风衣层完美衔接）
    idle_legs_poly = [
        (378, 520), (625, 520), (635, 760), (705, 860),
        (705, 968), (305, 968), (315, 765), (368, 620),
    ]
    idle_legs = extract_masked_part(raw, idle_legs_poly)

    return {
        "head": (head, (490, 250)),        # 颈部枢轴
        "torso": (torso, (492, 515)),      # 腰髋枢轴
        "arm_gun": (arm_gun, (440, 290)),  # 肩部枢轴
        "boot": (boot, (574, 785)),        # 踝部枢轴
        "knee": (knee, (598, 700)),        # 膝盖中心
        "idle_legs": (idle_legs, (492, 515)),
    }


def stamp_part(
    canvas: Image.Image,
    part_img: Image.Image,
    src_pivot: tuple[float, float],
    dst_pivot: tuple[float, float],
    scale: float,
    angle_deg: float = 0.0,
    darken: float = 1.0,
):
    """将高清部件围绕 src_pivot 旋转并缩放后，精准锚定贴到画布 dst_pivot，同时做硬边清理。"""
    bbox = part_img.getbbox()
    if not bbox:
        return
    # 裁剪到紧包盒并计算新枢轴
    pad = 8
    x0 = max(0, bbox[0] - pad)
    y0 = max(0, bbox[1] - pad)
    x1 = min(part_img.width, bbox[2] + pad)
    y1 = min(part_img.height, bbox[3] + pad)
    crop = part_img.crop((x0, y0, x1, y1))
    px = src_pivot[0] - x0
    py = src_pivot[1] - y0

    # 先在高清空间缩放，再旋转，避免低像素多次采样失真
    sw = max(2, int(round(crop.width * scale * 2.0)))
    sh = max(2, int(round(crop.height * scale * 2.0)))
    scaled = crop.resize((sw, sh), Image.Resampling.LANCZOS)
    spx = px * scale * 2.0
    spy = py * scale * 2.0

    # 把枢轴放在临时大画布中心旋转
    diag = int(math.hypot(sw, sh)) + 16
    tmp = Image.new("RGBA", (diag * 2, diag * 2), (0, 0, 0, 0))
    tmp.paste(scaled, (int(round(diag - spx)), int(round(diag - spy))), scaled)

    if abs(angle_deg) > 0.05:
        # PIL rotate 正值是逆时针，这里约定正角度为顺时针（更直观）
        tmp = tmp.rotate(-angle_deg, resample=Image.Resampling.BICUBIC, expand=False)

    # 压回 1x 目标像素空间
    final = tmp.resize((diag, diag), Image.Resampling.LANCZOS)
    final = hard_alpha(final, thresh=115)
    if darken < 0.99:
        final = darken_image(final, darken)

    cx = diag * 0.5
    cy = diag * 0.5
    ox = int(round(dst_pivot[0] - cx))
    oy = int(round(dst_pivot[1] - cy))
    canvas.alpha_composite(final, (ox, oy))


def draw_thick_capsule(draw: ImageDraw.ImageDraw, p0, p1, r0, r1, fill):
    steps = max(8, int(math.hypot(p1[0] - p0[0], p1[1] - p0[1]) * 2))
    for i in range(steps + 1):
        t = i / steps
        x = p0[0] + (p1[0] - p0[0]) * t
        y = p0[1] + (p1[1] - p0[1]) * t
        r = r0 + (r1 - r0) * t
        draw.ellipse((x - r, y - r, x + r, y + r), fill=fill)


def render_scarf_layer(neck_pos, phase: float, is_running: bool, seed_idx: int) -> Image.Image:
    """
    真实行波方程驱动的双尾猩红余烬围巾 + 飘散火星粒子（独立图层，零闪烁）。
    """
    layer = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    nx, ny = neck_pos
    amp1 = 3.6 if is_running else 1.7
    amp2 = 4.2 if is_running else 2.1
    len1 = 34.0 if is_running else 28.0
    len2 = 26.0 if is_running else 23.0
    droop1 = 7.5 if is_running else 13.5
    droop2 = 14.5 if is_running else 20.0

    # 上尾主飘带
    pts1 = []
    segs = 18
    for i in range(segs + 1):
        u = i / segs
        x = nx - u * len1
        wave = math.sin(u * 4.8 - phase) * amp1 * (0.25 + 0.9 * u)
        y = ny + u * droop1 + wave
        pts1.append((x, y, u))

    # 下尾副飘带（相位略滞后，增加层次流动感）
    pts2 = []
    for i in range(segs + 1):
        u = i / segs
        x = nx - 2.0 - u * len2
        wave = math.sin(u * 5.2 - phase - 1.1) * amp2 * (0.2 + 0.95 * u)
        y = ny + 2.5 + u * droop2 + wave
        pts2.append((x, y, u))

    def paint_ribbon(pts, base_w, tip_w):
        # 分三遍绘制平滑色带，消除噪点，呈现高级 32-bit 像素聚类质感
        # Pass 1: 深红主体底色（宽）
        for i in range(len(pts) - 1):
            x0, y0, u0 = pts[i]
            x1, y1, u1 = pts[i + 1]
            r0 = base_w * (1.0 - u0) + tip_w * u0
            r1 = base_w * (1.0 - u1) + tip_w * u1
            col = COL_EMBER_ORANGE if u0 > 0.80 else COL_SCARF_DARK
            draw_thick_capsule(d, (x0, y0 + 0.6), (x1, y1 + 0.6), r0, r1, col)
        # Pass 2: 猩红中调（略偏上受光面）
        for i in range(len(pts) - 1):
            x0, y0, u0 = pts[i]
            x1, y1, u1 = pts[i + 1]
            r0 = (base_w * (1.0 - u0) + tip_w * u0) * 0.78
            r1 = (base_w * (1.0 - u1) + tip_w * u1) * 0.78
            if u0 > 0.82:
                col = COL_EMBER_GOLD
            elif u0 > 0.68:
                col = COL_EMBER_ORANGE
            else:
                col = COL_SCARF_MID
            draw_thick_capsule(d, (x0, y0 - 0.3), (x1, y1 - 0.3), r0, r1, col)
        # Pass 3: 顶缘亮高光丝
        for i in range(len(pts) - 1):
            x0, y0, u0 = pts[i]
            x1, y1, u1 = pts[i + 1]
            r0 = base_w * (1.0 - u0) + tip_w * u0
            if u0 < 0.72:
                d.line([(x0, y0 - r0 * 0.45), (x1, y1 - r0 * 0.45)], fill=COL_SCARF_LIGHT, width=1)

        # 尾部余烬分叉尖端
        tx, ty, _ = pts[-1]
        d.line([(tx, ty - 0.5), (tx - 3.5, ty - 2.0)], fill=COL_EMBER_ORANGE, width=1)
        d.line([(tx, ty + 1.0), (tx - 3.0, ty + 2.5)], fill=COL_EMBER_GOLD, width=1)

    paint_ribbon(pts2, 2.3, 1.3)
    paint_ribbon(pts1, 2.8, 1.4)

    # 先描出锐利 1px 黑边，再撒几颗发光余烬火星（不加黑边更通透）
    layer = add_pixel_outline(layer, COL_OUTLINE)
    d2 = ImageDraw.Draw(layer)
    # 循环火星粒子（轨迹随 phase 平滑向后飘散）
    for k in range(3 if is_running else 2):
        frac = ((phase / (2 * math.pi)) + k * 0.37) % 1.0
        tx, ty, _ = pts1[-1] if k % 2 == 0 else pts2[-1]
        ex = int(round(tx - 3 - frac * (16 if is_running else 8)))
        ey = int(round(ty - frac * (6 if is_running else 11) + math.sin(frac * 6 + k) * 1.8))
        if 1 <= ex < CANVAS_W - 1 and 1 <= ey < CANVAS_H - 1:
            col = COL_EMBER_GOLD if frac < 0.45 else COL_EMBER_ORANGE
            d2.point((ex, ey), fill=col)
            if frac < 0.35:
                d2.point((ex + 1, ey), fill=COL_EMBER_ORANGE)

    return layer


def render_coat_tail_layer(hip_pos, phase: float, is_running: bool) -> Image.Image:
    """
    弯曲波浪轮廓 + 自然褶皱的暗蓝战术长风衣后摆（滞后 1 帧 Follow-through 翻飞）。
    """
    layer = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    hx, hy = hip_pos
    lag_phase = phase - 0.85
    back_reach = 25.5 if is_running else 19.0
    drop = 20.5 if is_running else 25.0
    wave_amp = 3.4 if is_running else 1.1

    # 用 10 段弯曲脊线采样上下两条布料弧边，告别生硬直线梯形！
    top_edge = []
    bot_edge = []
    segs = 10
    for i in range(segs + 1):
        u = i / segs
        w = math.sin(u * 3.8 - lag_phase * 2.0) * wave_amp * (u ** 1.1)
        # 上缘（迎风弧）
        tx = hx - 3.5 - (u ** 0.92) * back_reach
        ty = hy - 1.0 + (u ** 1.15) * (drop * 0.78) - w
        top_edge.append((tx, ty))
        # 下缘（尾端收尖形成帅气燕尾风衣角）
        width_scale = math.sin(u * math.pi * 0.82 + 0.35)
        bx = tx + 5.5 + 4.5 * width_scale
        by = ty + 4.5 + 5.0 * width_scale + (0.6 * w)
        bot_edge.append((bx, by))

    # 内衬深暗阴影偏移
    inner_poly = top_edge + [(x + 1.5, y + 1.5) for x, y in reversed(bot_edge)]
    d.polygon(inner_poly, fill=COL_COAT_INNER)

    # 主布料面
    outer_poly = top_edge + list(reversed(bot_edge))
    d.polygon(outer_poly, fill=COL_COAT_DARK)

    # 中间受光褶皱带
    mid_edge = [((t[0] + b[0]) * 0.5, (t[1] + b[1]) * 0.5 - 0.5) for t, b in zip(top_edge, bot_edge)]
    d.polygon(top_edge + list(reversed(mid_edge)), fill=COL_COAT_MID)
    d.line(top_edge, fill=COL_COAT_HIGH, width=1)

    return add_pixel_outline(layer, COL_OUTLINE)


def render_articulated_leg(
    parts,
    hip_pos: tuple[float, float],
    thigh_deg: float,
    knee_bend_deg: float,
    ankle_deg: float,
    scale: float,
    is_back: bool,
) -> Image.Image:
    """
    2-bone 真实关节奔跑腿：
    - thigh_deg: 相对垂直向下(+Y)的前摆角（正值=向前/右抬腿，负值=向后/左蹬腿）
    - knee_bend_deg: 小腿向后折叠的弯曲角（正值=小腿往后弯）
    - ankle_deg: 战靴额外旋转角
    """
    layer = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    thigh_len = 13.5
    shin_len = 12.5

    # 计算膝盖与脚踝坐标
    t_rad = math.radians(thigh_deg)
    kx = hip_pos[0] + math.sin(t_rad) * thigh_len
    ky = hip_pos[1] + math.cos(t_rad) * thigh_len

    s_rad = math.radians(thigh_deg - knee_bend_deg)
    ax = kx + math.sin(s_rad) * shin_len
    ay = ky + math.cos(s_rad) * shin_len

    # 颜色按前后腿做景深压暗
    c_mid = COL_PANT_DARK if is_back else COL_PANT_MID
    c_high = COL_PANT_MID if is_back else COL_PANT_HIGH
    c_dark = (18, 22, 32, 255) if is_back else COL_PANT_DARK

    # 大腿与小腿主体
    draw_thick_capsule(d, hip_pos, (kx, ky), 4.0, 3.3, c_mid)
    draw_thick_capsule(d, (kx, ky), (ax, ay), 3.1, 2.6, c_dark)

    # 腿前侧高光条（受光面立体感）
    hx0 = hip_pos[0] + math.cos(t_rad) * 1.4
    hy0 = hip_pos[1] - math.sin(t_rad) * 1.4
    hx1 = kx + math.cos(t_rad) * 1.2
    hy1 = ky - math.sin(t_rad) * 1.2
    d.line([(hx0, hy0), (hx1, hy1)], fill=c_high, width=2)

    # 大腿战术绑带
    mx = hip_pos[0] + (kx - hip_pos[0]) * 0.45
    my = hip_pos[1] + (ky - hip_pos[1]) * 0.45
    nx = math.cos(t_rad) * 3.5
    ny = -math.sin(t_rad) * 3.5
    d.line([(mx - nx, my - ny), (mx + nx, my + ny)], fill=COL_STRAP, width=2)

    layer = add_pixel_outline(layer, COL_OUTLINE)

    # 贴上定妆原画高精金属护膝 & 系带军靴！
    darken = 0.76 if is_back else 1.0
    boot_angle = -(thigh_deg - knee_bend_deg) + ankle_deg
    stamp_part(layer, parts["boot"][0], parts["boot"][1], (ax, ay - 1.5), scale * 0.96, boot_angle, darken=darken)
    stamp_part(layer, parts["knee"][0], parts["knee"][1], (kx + 1.0, ky), scale * 0.98, -thigh_deg * 0.5, darken=darken)

    return layer


def render_run_dust_layer(frame_idx: int) -> Image.Image:
    """落地着地帧（Frame 0, 1, 4, 5）触发脚底像素扬尘，极大强化接地重量感。"""
    layer = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    sub = frame_idx % 4
    # sub==0 刚着地爆出尘团，sub==1 扩散飘散，sub==2 淡出残留
    if sub == 0:
        d.rectangle((37, 87, 41, 89), fill=COL_DUST)
        d.rectangle((34, 88, 36, 90), fill=(120, 130, 150, 190))
    elif sub == 1:
        d.rectangle((30, 85, 34, 88), fill=(150, 160, 178, 180))
        d.rectangle((26, 87, 28, 89), fill=(110, 120, 140, 140))
    elif sub == 2:
        d.rectangle((22, 84, 24, 86), fill=(120, 130, 150, 110))
    return layer


def add_visor_gleam(head_layer: Image.Image, frame_idx: int, total_frames: int, head_center: tuple[float, float]):
    """待机呼吸时给护目镜加一道细腻的琥珀金扫描流光。"""
    if frame_idx not in (2, 3):
        return
    d = ImageDraw.Draw(head_layer)
    gx = int(round(head_center[0] + (1 if frame_idx == 2 else 3)))
    gy = int(round(head_center[1] - 6))
    d.line([(gx, gy - 1), (gx + 1, gy + 1)], fill=(255, 245, 190, 235), width=1)


def build_run8_animation(parts):
    """
    8 帧标准 32-bit 冲刺奔跑循环（每帧 75ms ≈ 13.3 FPS）：
    严格遵守 Richard Williams 8-frame Run Cycle：
    0: Contact  1: Down(最低)  2: Passing  3: Up(腾空最高)
    4: Contact  5: Down(最低)  6: Passing  7: Up(腾空最高)
    """
    scale = 0.084
    base_hip_x = 46.0
    base_hip_y = 52.0

    # 每帧重心上下起伏（着地 F1/F5 稳踩地面，F2/F6 压低吸震，F4/F8 蹬离腾空最高点）
    hip_bob = [1.0, 2.4, 0.4, -2.8, 1.0, 2.4, 0.4, -2.8]
    # 上半身冲刺前倾角（顺时针为正，向前/右倾！）
    torso_lean = [10.5, 13.5, 11.0, 8.0, 10.5, 13.5, 11.0, 8.0]
    # 头部抵消大部分前倾，目光稳稳锁定前方敌人
    head_tilt = [2.5, 4.5, 3.0, 1.0, 2.5, 4.5, 3.0, 1.0]

    # 单腿 8 帧关节表: (thigh_deg, knee_bend_deg, ankle_deg)
    # 0=前跨着地, 1=承重压膝, 2=向后推蹬, 3=后蹬离地伸展,
    # 4=后摆折叠, 5=前收高抬膝, 6=过中线高抬, 7=前伸准备着地
    leg_cycle = [
        (32.0, 12.0, -14.0),   # 0: Contact (前脚着地)
        (10.0, 28.0, 4.0),     # 1: Down (压低吸震)
        (-16.0, 16.0, 12.0),   # 2: Push-off (推蹬)
        (-38.0, 26.0, 22.0),   # 3: Airborne rear (后蹬腾空)
        (-28.0, 68.0, 18.0),   # 4: Fold back (后腿折叠回收)
        (4.0, 74.0, 8.0),      # 5: Passing high knee (高抬膝穿过)
        (34.0, 52.0, -4.0),    # 6: Drive knee forward (向前顶膝)
        (44.0, 20.0, -12.0),   # 7: Reach for contact (前伸落脚)
    ]

    layer_names = ["Dust", "Scarf", "CoatTail", "BackLeg", "Torso", "Head", "FrontLeg", "ArmGun"]
    frames_by_layer = {name: [] for name in layer_names}
    composites = []

    for f in range(8):
        phase = (f / 8.0) * 2.0 * math.pi
        hip_y = base_hip_y + hip_bob[f]
        hip_pos = (base_hip_x, hip_y)

        # 躯干前倾计算出肩部与颈部跟随位置（真实人体联动，绝不焊死！）
        lean_rad = math.radians(torso_lean[f])
        shoulder_dx = math.sin(lean_rad) * 19.0
        shoulder_dy = -math.cos(lean_rad) * 19.0
        neck_dx = math.sin(lean_rad) * 22.5
        neck_dy = -math.cos(lean_rad) * 22.5

        neck_pos = (base_hip_x + neck_dx - 1.5, hip_y + neck_dy)

        # 滞后 1 帧的“特工稳枪缓冲”：身体上下颠 5.8px，枪臂只优雅缓冲起伏 2px！
        lag_f = (f - 1) % 8
        arm_bob = hip_bob[lag_f] * 0.42
        arm_angle = (torso_lean[lag_f] - 10.5) * 0.65
        arm_pivot = (
            base_hip_x + shoulder_dx - 3.5 + math.cos(phase) * 0.9,
            base_hip_y + arm_bob + shoulder_dy + 2.5,
        )

        # 前后腿相位严格差 4 帧（180°）
        fl = leg_cycle[f]
        bl = leg_cycle[(f + 4) % 8]

        l_dust = render_run_dust_layer(f)
        l_scarf = render_scarf_layer((neck_pos[0] - 5.0, neck_pos[1] + 2.5), phase, is_running=True, seed_idx=f)
        l_coat = render_coat_tail_layer((base_hip_x - 2.0, hip_y + 1.0), phase, is_running=True)
        l_bleg = render_articulated_leg(parts, (base_hip_x + 1.0, hip_y + 1.5), bl[0], bl[1], bl[2], scale, is_back=True)

        l_torso = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        stamp_part(l_torso, parts["torso"][0], parts["torso"][1], hip_pos, scale, torso_lean[f])

        l_head = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        stamp_part(l_head, parts["head"][0], parts["head"][1], neck_pos, scale, head_tilt[f])

        l_fleg = render_articulated_leg(parts, (base_hip_x - 1.0, hip_y + 1.5), fl[0], fl[1], fl[2], scale, is_back=False)

        l_arm = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        stamp_part(l_arm, parts["arm_gun"][0], parts["arm_gun"][1], arm_pivot, scale, arm_angle)

        frame_layers = {
            "Dust": l_dust,
            "Scarf": l_scarf,
            "CoatTail": l_coat,
            "BackLeg": l_bleg,
            "Torso": l_torso,
            "Head": l_head,
            "FrontLeg": l_fleg,
            "ArmGun": l_arm,
        }

        comp = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        for name in layer_names:
            frames_by_layer[name].append(frame_layers[name])
            comp.alpha_composite(frame_layers[name])
        composites.append(comp)

    return layer_names, frames_by_layer, composites


def build_idle6_animation(parts):
    """
    6 帧细腻动态待机循环（每帧 125ms = 8 FPS）：
    原画级稳健站姿 + 柔和胸腔呼吸 + 滞后稳枪微动 + 护目镜流光 + 舒缓行波围巾 + 微风风衣摆。
    """
    scale = 0.084
    base_hip_x = 46.0
    base_hip_y = 53.5

    breath = [0.0, 0.4, 1.0, 1.0, 0.4, 0.0]
    layer_names = ["Scarf", "CoatTail", "Legs", "Torso", "Head", "ArmGun"]
    frames_by_layer = {name: [] for name in layer_names}
    composites = []

    for f in range(6):
        phase = (f / 6.0) * 2.0 * math.pi
        b = breath[f]
        lag_b = breath[(f - 1) % 6]

        hip_pos = (base_hip_x, base_hip_y)
        torso_pos = (base_hip_x, base_hip_y + b)
        neck_pos = (base_hip_x - 0.5, base_hip_y - 22.0 + b)
        arm_pos = (base_hip_x - 4.2, base_hip_y - 18.8 + lag_b)

        l_scarf = render_scarf_layer((neck_pos[0] - 5.5, neck_pos[1] + 2.0), phase, is_running=False, seed_idx=f)
        l_coat = render_coat_tail_layer((base_hip_x - 2.0, base_hip_y + 1.0), phase, is_running=False)

        l_legs = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        stamp_part(l_legs, parts["idle_legs"][0], parts["idle_legs"][1], hip_pos, scale, 0.0)

        l_torso = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        stamp_part(l_torso, parts["torso"][0], parts["torso"][1], torso_pos, scale, 0.0)

        l_head = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        stamp_part(l_head, parts["head"][0], parts["head"][1], neck_pos, scale, 0.0)
        add_visor_gleam(l_head, f, 6, neck_pos)

        l_arm = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        stamp_part(l_arm, parts["arm_gun"][0], parts["arm_gun"][1], arm_pos, scale, lag_b * 0.8)

        frame_layers = {
            "Scarf": l_scarf,
            "CoatTail": l_coat,
            "Legs": l_legs,
            "Torso": l_torso,
            "Head": l_head,
            "ArmGun": l_arm,
        }

        comp = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        for name in layer_names:
            frames_by_layer[name].append(frame_layers[name])
            comp.alpha_composite(frame_layers[name])
        composites.append(comp)

    return layer_names, frames_by_layer, composites


def save_outputs(tag: str, layer_names, frames_by_layer, composites, frame_ms: int):
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    tmp_dir = LAYERS_TMP / tag
    tmp_dir.mkdir(parents=True, exist_ok=True)

    # 1. 保存合并后的横向 SpriteSheet PNG（游戏直接可用）
    n = len(composites)
    sheet = Image.new("RGBA", (CANVAS_W * n, CANVAS_H), (0, 0, 0, 0))
    for i, c in enumerate(composites):
        sheet.paste(c, (i * CANVAS_W, 0), c)
    sheet_path = OUT_DIR / f"ember_hunter_{tag}_sheet.png"
    sheet.save(sheet_path)

    # 2. 保存带暗地牢底色 + 地面线的 4x 放大检视平铺图（方便肉眼查每一帧细节与重心起伏）
    zoom = 3
    strip_bg = Image.new("RGBA", (CANVAS_W * zoom * n, CANVAS_H * zoom), (28, 24, 38, 255))
    sd = ImageDraw.Draw(strip_bg)
    gy = int(GROUND_Y * zoom)
    sd.line([(0, gy), (strip_bg.width, gy)], fill=(247, 118, 34, 150), width=2)
    for i, c in enumerate(composites):
        z = c.resize((CANVAS_W * zoom, CANVAS_H * zoom), Image.Resampling.NEAREST)
        strip_bg.alpha_composite(z, (i * CANVAS_W * zoom, 0))
        sd.line([(i * CANVAS_W * zoom, 0), (i * CANVAS_W * zoom, strip_bg.height)], fill=(70, 62, 96, 120), width=1)
        sd.text((i * CANVAS_W * zoom + 8, 8), f"F{i+1}", fill=(254, 231, 97, 255))
    strip_path = OUT_DIR / f"ember_hunter_{tag}_strip_3x.png"
    strip_bg.save(strip_path)

    # 3. 保存 4x 整数放大流畅预览 GIF（暗地牢背景 + 地面脚底投影，模拟真实游戏观感！）
    gif_zoom = 4
    gif_frames = []
    for c in composites:
        bg = Image.new("RGBA", (CANVAS_W * gif_zoom, CANVAS_H * gif_zoom), (28, 24, 38, 255))
        gd = ImageDraw.Draw(bg)
        # 地牢地板暗示线与脚底投影
        gd.rectangle((0, int(74 * gif_zoom), bg.width, bg.height), fill=(38, 34, 52, 255))
        gd.ellipse(
            (int(30 * gif_zoom), int(87 * gif_zoom), int(62 * gif_zoom), int(93 * gif_zoom)),
            fill=(16, 13, 22, 165),
        )
        z = c.resize((CANVAS_W * gif_zoom, CANVAS_H * gif_zoom), Image.Resampling.NEAREST)
        bg.alpha_composite(z)
        gif_frames.append(bg.convert("P", palette=Image.Palette.ADAPTIVE, colors=255))

    gif_path = OUT_DIR / f"ember_hunter_{tag}_preview_4x.gif"
    gif_frames[0].save(
        gif_path,
        save_all=True,
        append_images=gif_frames[1:],
        duration=frame_ms,
        loop=0,
        optimize=False,
    )

    # 4. 导出各独立图层的帧 PNG + manifest，调用 Aseprite Lua 脚本打包真正的多图层 .aseprite 工程！
    manifest = {
        "width": CANVAS_W,
        "height": CANVAS_H,
        "frames": n,
        "duration_sec": frame_ms / 1000.0,
        "out_ase": str(OUT_DIR / f"ember_hunter_{tag}_multilayer.aseprite"),
        "layers": [],
    }
    for lname in layer_names:
        paths = []
        for i, img in enumerate(frames_by_layer[lname]):
            p = tmp_dir / f"{lname}_f{i:02d}.png"
            img.save(p)
            paths.append(str(p))
        manifest["layers"].append({"name": lname, "files": paths})

    manifest_path = tmp_dir / "manifest.json"
    manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")

    if Path(ASEPRITE_EXE).exists() and PACK_LUA.exists():
        subprocess.run(
            [ASEPRITE_EXE, "-b", "--script-param", f"manifest={manifest_path}", "--script", str(PACK_LUA)],
            check=True,
        )

    print(f"[OK] {tag}: sheet={sheet_path.name}, gif={gif_path.name}, ase={Path(manifest['out_ase']).name}")


def main():
    raw = Image.open(RAW_IDLE).convert("RGBA")
    parts = extract_parts(raw)

    run_layers, run_data, run_comps = build_run8_animation(parts)
    save_outputs("run8", run_layers, run_data, run_comps, frame_ms=76)  # ~13.1 FPS

    idle_layers, idle_data, idle_comps = build_idle6_animation(parts)
    save_outputs("idle6", idle_layers, idle_data, idle_comps, frame_ms=130)  # ~7.7 FPS


if __name__ == "__main__":
    main()
