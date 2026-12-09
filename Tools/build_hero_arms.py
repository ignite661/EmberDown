"""
EmberDown 自机「素体 + 肩膀武器挂点」分离资产构建器：
1. 导出 1 套通用无手臂 32-bit 素体表（6 帧待机 + 8 帧奔跑），彻底告别武器组合爆炸！
2. 导出所有独立肩膀挂点手臂（统一 96x96 画布，肩膀枢轴严格对齐画布中心 (48, 48)）：
   - arm_pistol.png        : 原版 32-bit 高精金属肩甲 + 消音手枪
   - arm_m4a1.png          : 同风格 32-bit 金属肩甲 + 双手持战术 M4A1 步枪（红点瞄具+弹匣+护木）
   - arm_knife_slash_3f.png: 3 帧战术快刀挥砍（F0 拔刀星芒蓄势 -> F1 极速斜劈 -> F2 收势回刃）
3. 输出 4x 组合验证预览图，并打印每帧精确肩膀挂点偏移供 PlayerController.cs 零误差同步。
"""

import math
import sys
from pathlib import Path
from PIL import Image, ImageDraw

TOOLS_DIR = Path(r"d:\Godot\GodotProject\EmberDown\Tools")
sys.path.insert(0, str(TOOLS_DIR))
import build_hero_v2 as rig

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_RIG = ROOT / "Assets" / "Sprites" / "Player" / "Rig"
PREVIEW_PATH = ROOT / "Tools" / "raw_cache" / "hero_rig_preview_4x.png"

PIVOT = (48.0, 48.0)

# 32-bit Dark-Ember Tactical Steel Palette
OUTLINE = (16, 13, 22, 255)
SLEEVE_DARK = (26, 33, 44, 255)
SLEEVE_MID = (42, 52, 66, 255)
SLEEVE_HIGH = (64, 78, 96, 255)
GLOVE_DARK = (22, 20, 26, 255)
GLOVE_MID = (40, 37, 46, 255)
GUN_DARK = (28, 30, 38, 255)
GUN_MID = (52, 56, 68, 255)
GUN_LIGHT = (88, 94, 110, 255)
GUN_SPEC = (146, 156, 174, 255)
RED_DOT = (255, 76, 86, 255)
BLADE_DARK = (92, 108, 128, 255)
BLADE_MID = (168, 188, 212, 255)
BLADE_BRIGHT = (232, 244, 255, 255)
BLADE_WHITE = (255, 255, 255, 255)
EMBER_ORANGE = (242, 118, 36, 255)
EMBER_GOLD = (254, 218, 94, 255)


def extract_shoulder_pauldron(arm_pistol_96: Image.Image) -> Image.Image:
    """保留原版 32-bit 高精金属肩甲与上臂起端，确保所有新武器与素体零色差、零接缝。"""
    mask = Image.new("L", arm_pistol_96.size, 0)
    d = ImageDraw.Draw(mask)
    # 肩膀枢轴在 (48, 48)，只裁取肩甲和上臂根部区域
    d.ellipse((39, 41, 56, 56), fill=255)
    out = Image.new("RGBA", arm_pistol_96.size, (0, 0, 0, 0))
    out.paste(arm_pistol_96, (0, 0), mask)
    return out


def draw_capsule(draw: ImageDraw.ImageDraw, p0, p1, r0, r1, fill):
    steps = max(10, int(math.hypot(p1[0] - p0[0], p1[1] - p0[1]) * 3))
    for i in range(steps + 1):
        t = i / steps
        x = p0[0] + (p1[0] - p0[0]) * t
        y = p0[1] + (p1[1] - p0[1]) * t
        r = r0 + (r1 - r0) * t
        draw.ellipse((x - r, y - r, x + r, y + r), fill=fill)


def build_arm_pistol(parts, scale=0.084) -> Image.Image:
    canvas = Image.new("RGBA", (rig.CANVAS_W, rig.CANVAS_H), (0, 0, 0, 0))
    rig.stamp_part(canvas, parts["arm_gun"][0], parts["arm_gun"][1], PIVOT, scale, 0.0)
    return canvas


def build_arm_m4a1(pauldron: Image.Image) -> Image.Image:
    """32-bit 暗黑战术双手 M4A1 卡宾步枪手臂（肩膀枢轴严格对齐 (48, 48)）。"""
    layer = Image.new("RGBA", (rig.CANVAS_W, rig.CANVAS_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    # 1. 后手（托握护木的左手与小臂，压在枪身下后方；整体下移 2px 完美露出猎人发光护目镜！）
    draw_capsule(d, (54, 54), (69, 51), 2.3, 2.0, SLEEVE_DARK)
    draw_capsule(d, (68, 51), (72, 50), 2.1, 1.9, GLOVE_DARK)

    # 2. 步枪主体（暗钢枪托 -> 机匣 -> 护木 -> 长枪管与消焰器）
    d.polygon([(42, 47), (52, 48), (52, 52), (43, 54)], fill=GUN_DARK)
    d.line([(43, 48), (51, 48)], fill=GUN_MID, width=1)

    # 主机匣 Receiver (x=52..66, y=46..52)
    d.rectangle((52, 46, 66, 52), fill=GUN_DARK)
    d.rectangle((53, 47, 65, 50), fill=GUN_MID)
    d.line([(53, 47), (65, 47)], fill=GUN_LIGHT, width=1)
    d.rectangle((57, 48, 61, 49), fill=GUN_SPEC)

    # 顶部战术红点全息瞄具 (x=55..62, y=43..46)
    d.rectangle((55, 43, 62, 46), fill=GUN_DARK)
    d.line([(56, 43), (61, 43)], fill=GUN_LIGHT, width=1)
    d.point((61, 44), fill=RED_DOT)
    d.point((60, 44), fill=(180, 40, 50, 255))

    # 手枪握把 + 弧形 30 发弹匣
    d.polygon([(53, 52), (56, 52), (54, 58), (51, 57)], fill=GLOVE_DARK)
    d.polygon([(60, 52), (64, 52), (66, 59), (62, 60)], fill=GUN_DARK)
    d.line([(62, 53), (64, 58)], fill=GUN_MID, width=1)
    d.line([(63, 53), (65, 57)], fill=GUN_LIGHT, width=1)

    # 皮卡汀尼战术护木 Handguard (x=66..78, y=46..51)
    d.rectangle((66, 46, 78, 51), fill=GUN_DARK)
    d.line([(66, 47), (77, 47)], fill=GUN_LIGHT, width=1)
    for rx in (68, 71, 74, 76):
        d.point((rx, 49), fill=GUN_MID)

    # 标志性 M4A1 三角形 A 型前准星 + 缩颈枪管 + 鸟笼消焰器 (x=78..90)
    d.polygon([(77, 49), (79, 42), (80, 42), (81, 49)], fill=GUN_LIGHT)
    d.point((79, 45), fill=(0, 0, 0, 0))  # 三角准星镂空！
    d.rectangle((81, 47, 86, 49), fill=GUN_MID)
    d.line([(81, 47), (85, 47)], fill=GUN_SPEC, width=1)
    d.rectangle((86, 46, 90, 50), fill=GUN_DARK)
    d.point((88, 47), fill=GUN_LIGHT)

    # 3. 托护木左手手套
    d.rectangle((69, 50, 74, 53), fill=GLOVE_MID)
    d.point((71, 51), fill=GUN_LIGHT)

    # 4. 前臂（扣扳机右手 + 风衣袖口）
    draw_capsule(d, (46, 49), (51, 56), 3.1, 2.5, SLEEVE_DARK)
    draw_capsule(d, (46, 48), (50, 55), 2.1, 1.7, SLEEVE_MID)
    draw_capsule(d, (51, 55), (56, 54), 2.4, 2.0, SLEEVE_MID)
    draw_capsule(d, (51, 54), (55, 53), 1.4, 1.2, SLEEVE_HIGH)
    d.ellipse((53, 52, 58, 57), fill=GLOVE_MID)
    d.point((56, 53), fill=GUN_LIGHT)

    outlined = rig.add_pixel_outline(layer, OUTLINE)
    # 把原版 32-bit 金属肩甲盖回肩部最上层，实现与素体 100% 原画级融合！
    outlined.alpha_composite(pauldron)
    return outlined


def draw_tactical_blade(draw: ImageDraw.ImageDraw, grip, tip, width=2.8, ember_edge=True):
    """绘制军用 M9 Bayonet 刺刀（军用橄榄绿罗纹握柄 + 钢护手与套环 + 锯齿刀背 + 血槽冷钢宽刃）。"""
    gx, gy = grip
    tx, ty = tip
    dx, dy = tx - gx, ty - gy
    length = max(1.0, math.hypot(dx, dy))
    ux, uy = dx / length, dy / length
    nx, ny = -uy, ux

    # 军用橄榄绿刀柄 + 钢制尾盖
    p_pommel = (gx - ux * 6.0, gy - uy * 6.0)
    draw_capsule(draw, p_pommel, grip, 1.5, 1.5, (56, 72, 52, 255))
    draw.ellipse((p_pommel[0] - 1.4, p_pommel[1] - 1.4, p_pommel[0] + 1.4, p_pommel[1] + 1.4), fill=GUN_MID)

    # 标志性 M9 钢制护手 + 枪口套环突出端
    g1 = (gx + nx * 3.8, gy + ny * 3.8)
    g2 = (gx - nx * 4.4, gy - ny * 4.4)
    draw.line([g1, g2], fill=GUN_LIGHT, width=2)
    draw.point((int(round(g2[0])), int(round(g2[1]))), fill=BLADE_BRIGHT)

    # M9 宽刃 Clip-point 刀身（含锯齿刀背）
    mid_x = gx + ux * (length * 0.72)
    mid_y = gy + uy * (length * 0.72)
    poly_dark = [
        (gx + nx * width, gy + ny * width),
        (mid_x + nx * (width * 0.85), mid_y + ny * (width * 0.85)),
        (tx, ty),
        (mid_x - nx * (width * 0.85), mid_y - ny * (width * 0.85)),
        (gx - nx * (width * 0.85), gy - ny * (width * 0.85)),
    ]
    draw.polygon(poly_dark, fill=BLADE_DARK)

    # 刀背锯齿点（3~4 颗清晰像素齿）
    for s in (0.18, 0.34, 0.50, 0.64):
        sx = gx + ux * (length * s) - nx * (width + 0.9)
        sy = gy + uy * (length * s) - ny * (width + 0.9)
        draw.point((int(round(sx)), int(round(sy))), fill=BLADE_BRIGHT)

    # 锋利反光刃面 + 极亮主刃边
    poly_mid = [
        (gx + nx * (width * 0.85), gy + ny * (width * 0.85)),
        (mid_x + nx * (width * 0.80), mid_y + ny * (width * 0.80)),
        (tx, ty),
        (gx + nx * 0.1, gy + ny * 0.1),
    ]
    draw.polygon(poly_mid, fill=BLADE_MID)
    draw.line([(gx + nx * width * 0.9, gy + ny * width * 0.9), (tx, ty)], fill=BLADE_BRIGHT, width=1)
    draw.point((int(round(tx)), int(round(ty))), fill=BLADE_WHITE)

    # 深凹血槽
    draw.line(
        [(gx + ux * 3.0 - nx * 0.4, gy + uy * 3.0 - ny * 0.4),
         (gx + ux * (length * 0.58) - nx * 0.4, gy + uy * (length * 0.58) - ny * 0.4)],
        fill=GUN_DARK,
        width=1,
    )


def draw_glint_star(draw: ImageDraw.ImageDraw, cx, cy, r=6):
    """出鞘瞬间冷钢十字星芒！"""
    draw.line([(cx - r, cy), (cx + r, cy)], fill=BLADE_WHITE, width=1)
    draw.line([(cx, cy - r), (cx, cy + r)], fill=BLADE_WHITE, width=1)
    draw.line([(cx - r // 2, cy - r // 2), (cx + r // 2, cy + r // 2)], fill=EMBER_GOLD, width=1)
    draw.line([(cx - r // 2, cy + r // 2), (cx + r // 2, cy - r // 2)], fill=EMBER_GOLD, width=1)
    draw.rectangle((cx - 1, cy - 1, cx + 1, cy + 1), fill=BLADE_WHITE)


def build_arm_knife_3f(pauldron: Image.Image) -> Image.Image:
    """
    3 帧战术快刀挥砍手臂精灵表（288x96，每帧肩膀中心都在 (48, 48)）：
    - F0 (拔刀蓄势)：反手收刀至胸侧，刀尖闪耀出鞘十字星芒！
    - F1 (极速斜劈)：手臂全力前探挥出，伴随凌厉刀锋涂抹光影！
    - F2 (收势回刃)：手臂前下收尾，余势未尽准备瞬间回枪！
    """
    sheet = Image.new("RGBA", (rig.CANVAS_W * 3, rig.CANVAS_H), (0, 0, 0, 0))

    # --- Frame 0: Unsheathe Windup (拔刀闪芒) ---
    f0 = Image.new("RGBA", (rig.CANVAS_W, rig.CANVAS_H), (0, 0, 0, 0))
    d0 = ImageDraw.Draw(f0)
    # 刀在手后，反手蓄势向上后仰
    draw_tactical_blade(d0, grip=(41, 45), tip=(26, 30), width=2.2, ember_edge=True)
    draw_capsule(d0, (47, 48), (43, 52), 3.0, 2.4, SLEEVE_DARK)
    draw_capsule(d0, (47, 47), (43, 51), 1.9, 1.5, SLEEVE_MID)
    draw_capsule(d0, (43, 52), (40, 45), 2.3, 1.9, SLEEVE_MID)
    d0.ellipse((38, 42, 43, 47), fill=GLOVE_MID)
    f0 = rig.add_pixel_outline(f0, OUTLINE)
    f0.alpha_composite(pauldron)
    # 出鞘十字冷芒画在最顶层（不加黑描边才通透发光！）
    draw_glint_star(ImageDraw.Draw(f0), 27, 31, r=6)
    sheet.paste(f0, (0, 0), f0)

    # --- Frame 1: High-Speed Diagonal Cleave (极速大弧前劈，干净锐利配合顶层 pixelfx 月牙刀光！) ---
    f1 = Image.new("RGBA", (rig.CANVAS_W, rig.CANVAS_H), (0, 0, 0, 0))
    d1 = ImageDraw.Draw(f1)
    # 手臂全力前挥 + 长刃前刺横扫（无多余块状残影，让真正的 pixelfx 月牙刀光大放异彩！）
    draw_capsule(d1, (48, 48), (59, 45), 3.0, 2.3, SLEEVE_DARK)
    draw_capsule(d1, (48, 47), (59, 44), 1.9, 1.5, SLEEVE_MID)
    draw_capsule(d1, (59, 45), (69, 47), 2.3, 1.9, SLEEVE_MID)
    draw_capsule(d1, (59, 44), (68, 46), 1.4, 1.1, SLEEVE_HIGH)
    draw_tactical_blade(d1, grip=(70, 48), tip=(90, 43), width=2.5, ember_edge=True)
    d1.ellipse((67, 45, 73, 51), fill=GLOVE_MID)
    f1 = rig.add_pixel_outline(f1, OUTLINE)
    f1.alpha_composite(pauldron)
    # 刀尖一点极简白光闪芒
    draw_glint_star(ImageDraw.Draw(f1), 89, 43, r=3)
    sheet.paste(f1, (rig.CANVAS_W, 0), f1)

    # --- Frame 2: Follow-Through Recovery (顺势下收准备回枪) ---
    f2 = Image.new("RGBA", (rig.CANVAS_W, rig.CANVAS_H), (0, 0, 0, 0))
    d2 = ImageDraw.Draw(f2)
    draw_capsule(d2, (48, 48), (57, 53), 3.0, 2.3, SLEEVE_DARK)
    draw_capsule(d2, (48, 47), (57, 52), 1.9, 1.5, SLEEVE_MID)
    draw_capsule(d2, (57, 53), (65, 58), 2.3, 1.9, SLEEVE_MID)
    draw_tactical_blade(d2, grip=(66, 59), tip=(82, 66), width=2.2, ember_edge=True)
    d2.ellipse((63, 56, 68, 61), fill=GLOVE_MID)
    f2 = rig.add_pixel_outline(f2, OUTLINE)
    f2.alpha_composite(pauldron)
    sheet.paste(f2, (rig.CANVAS_W * 2, 0), f2)

    return sheet


def compose_body_only(layer_names, frames_by_layer, n_frames) -> Image.Image:
    sheet = Image.new("RGBA", (rig.CANVAS_W * n_frames, rig.CANVAS_H), (0, 0, 0, 0))
    for i in range(n_frames):
        comp = Image.new("RGBA", (rig.CANVAS_W, rig.CANVAS_H), (0, 0, 0, 0))
        for lname in layer_names:
            if lname == "ArmGun":
                continue
            comp.alpha_composite(frames_by_layer[lname][i])
        sheet.paste(comp, (i * rig.CANVAS_W, 0), comp)
    return sheet


def main():
    OUT_RIG.mkdir(parents=True, exist_ok=True)
    raw = Image.open(rig.RAW_IDLE).convert("RGBA")
    parts = rig.extract_parts(raw)

    # 1. 无手臂通用素体（1 套通吃所有未来武器！）
    idle_layers, idle_data, _ = rig.build_idle6_animation(parts)
    run_layers, run_data, _ = rig.build_run8_animation(parts)

    body_idle = compose_body_only(idle_layers, idle_data, 6)
    body_run = compose_body_only(run_layers, run_data, 8)
    body_idle.save(OUT_RIG / "hero_body_idle6.png")
    body_run.save(OUT_RIG / "hero_body_run8.png")

    # 2. 独立武器手臂部件（肩膀锚点全在画布中心 (48, 48)）
    arm_pistol = build_arm_pistol(parts, scale=0.084)
    pauldron = extract_shoulder_pauldron(arm_pistol)
    arm_m4a1 = build_arm_m4a1(pauldron)
    arm_knife = build_arm_knife_3f(pauldron)

    arm_pistol.save(OUT_RIG / "arm_pistol.png")
    arm_m4a1.save(OUT_RIG / "arm_m4a1.png")
    arm_knife.save(OUT_RIG / "arm_knife_slash_3f.png")

    # 3. 拼一张 4x 高清可视化质检图（左到右：素体 / 素体+M9 / 素体+M4A1 / 快刀F0 / 快刀F1 / 快刀F2）
    idle0 = body_idle.crop((0, 0, 96, 96))
    # Idle F0 肩膀坐标与 build_hero_v2.py 完全一致：(41.8, 34.7) -> 偏移 (-6, -13)
    sh_dx, sh_dy = int(round(41.8 - 48.0)), int(round(34.7 - 48.0))

    def overlay_arm(base_body, arm_img):
        c = base_body.copy()
        c.alpha_composite(arm_img, (sh_dx, sh_dy))
        return c

    panels = [
        ("Body Only", idle0),
        ("+ M9 Silenced", overlay_arm(idle0, arm_pistol)),
        ("+ M4A1 Rifle", overlay_arm(idle0, arm_m4a1)),
        ("Knife F0 Draw", overlay_arm(idle0, arm_knife.crop((0, 0, 96, 96)))),
        ("Knife F1 Cleave", overlay_arm(idle0, arm_knife.crop((96, 0, 192, 96)))),
        ("Knife F2 Follow", overlay_arm(idle0, arm_knife.crop((192, 0, 288, 96)))),
    ]
    zoom = 3
    pw, ph = 96 * zoom, 96 * zoom
    prev = Image.new("RGBA", (pw * len(panels), ph), (24, 20, 34, 255))
    pd = ImageDraw.Draw(prev)
    for idx, (label, im) in enumerate(panels):
        z = im.resize((pw, ph), Image.Resampling.NEAREST)
        prev.alpha_composite(z, (idx * pw, 0))
        pd.line([(idx * pw, 0), (idx * pw, ph)], fill=(80, 70, 110, 140), width=1)
        pd.text((idx * pw + 8, 8), label, fill=(254, 224, 96, 255))
    PREVIEW_PATH.parent.mkdir(parents=True, exist_ok=True)
    prev.save(PREVIEW_PATH)

    # 4. 打印 Idle6 与 Run8 每帧精确肩膀偏移（相对于 96x96 中心 (48, 48)）供 C# 直接使用
    print("=== Idle6 Arm Pivot Offsets (dx, dy, deg) ===")
    breath = [0.0, 0.4, 1.0, 1.0, 0.4, 0.0]
    for f in range(6):
        lag_b = breath[(f - 1) % 6]
        ax, ay = 46.0 - 4.2, 53.5 - 18.8 + lag_b
        print(f"  new({ax - 48.0:+.2f}f, {ay - 48.0:+.2f}f), // rot={lag_b * 0.8:+.2f}f")

    print("=== Run8 Arm Pivot Offsets (dx, dy, deg) ===")
    hip_bob = [1.8, 3.2, -1.0, -2.6, 1.8, 3.2, -1.0, -2.6]
    torso_lean = [10.0, 13.5, 11.5, 8.5, 10.0, 13.5, 11.5, 8.5]
    for f in range(8):
        phase = (f / 8.0) * 2.0 * math.pi
        lean_rad = math.radians(torso_lean[f])
        sdx = math.sin(lean_rad) * 19.0
        sdy = -math.cos(lean_rad) * 19.0
        lag_f = (f - 1) % 8
        abob = hip_bob[lag_f] * 0.42
        aang = (torso_lean[lag_f] - 10.5) * 0.65
        ax = 46.0 + sdx - 3.5 + math.cos(phase) * 0.9
        ay = 52.5 + abob + sdy + 2.5
        print(f"  new({ax - 48.0:+.2f}f, {ay - 48.0:+.2f}f), // rot={aang:+.2f}f")

    print(f"OK exported rig assets -> {OUT_RIG}")
    print(f"OK preview -> {PREVIEW_PATH}")


if __name__ == "__main__":
    main()
