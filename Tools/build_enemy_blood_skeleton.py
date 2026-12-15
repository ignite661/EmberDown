"""
EmberDown 首个满配原创 32-bit 标杆怪物工坊：血墓剑骸 (zombie_melee / reaper_skel)
严格对齐 COOP_BOARD.md 资产契约：
  - 单帧画布：96x84，角色水平中心 x=44，脚底严格对齐 y=72，默认面朝右
  - 实机缩放：0.88x（净高 ~43px，与 Ash 45px / 灰烬死灵 47px / 血月狂战魔 38px 100% 同频）
  - 产出 5 套精灵表至 Assets/Sprites/Enemies/：
      1. reaper_skel_idle8.png    (8f, 110ms)
      2. reaper_skel_walk8.png    (8f, 92ms, Mixamo 2D 步态曲线驱动)
      3. reaper_skel_attack12.png (12f, 56ms, F7 巨幅白金/炽金/猩红 Smear 重劈判定帧!)
      4. reaper_skel_hurt5.png    (5f, 52ms)
      5. reaper_skel_death12.png  (12f, 62ms, 甲骨裂红 + 像素级余烬化灰上浮消散!)
"""

from __future__ import annotations

import math
import sys
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
sys.path.insert(0, str(ROOT / "Tools"))

import enemy_art_lib as lib

OUT_DIR = ROOT / "Assets" / "Sprites" / "Enemies"
PREVIEW_DIR = ROOT / "Tools" / "raw_cache"
OUT_DIR.mkdir(parents=True, exist_ok=True)
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

W, H = 96, 84
CENTER_X = 44.0
GROUND_Y = 72.0


def solve_leg(hip: tuple[float, float], thigh_deg: float, shin_deg: float, l_thigh: float = 10.6, l_shin: float = 10.8):
    """
    依据关节角度（0°=垂直向下，正值=向前踢出，负值=向后蹬出）求膝盖、脚踝、脚尖坐标。
    """
    t_rad = math.radians(thigh_deg)
    knee = (hip[0] + math.sin(t_rad) * l_thigh, hip[1] + math.cos(t_rad) * l_thigh)
    s_rad = math.radians(shin_deg)
    ankle = (knee[0] + math.sin(s_rad) * l_shin, knee[1] + math.cos(s_rad) * l_shin)
    toe = (ankle[0] + 4.4, ankle[1] + 0.8)
    heel = (ankle[0] - 2.0, ankle[1] + 0.8)
    return knee, ankle, heel, toe


def draw_armored_leg(canvas: Image.Image, hip, knee, heel, toe, is_back: bool = False):
    """绘制重甲骸骨腿部：暗铁大腿 + 铁护膝亮脊 + 细长铁护胫 + 锐利尖头铁战靴。"""
    if is_back:
        c_d, c_m, c_h = lib.IRON_VOID, lib.IRON_VOID, lib.IRON_DARK
        b_d, b_m, b_h = lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID
    else:
        c_d, c_m, c_h = lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID
        b_d, b_m, b_h = lib.IRON_DARK, lib.IRON_MID, lib.IRON_HIGH

    # 大腿护甲
    lib.draw_shaded_capsule(canvas, hip, knee, 2.5, 2.1, c_d, c_m, c_h, outline=True)
    # 护胫小腿
    ankle = ((heel[0] + toe[0]) * 0.42, heel[1] - 0.8)
    lib.draw_shaded_capsule(canvas, knee, ankle, 2.1, 1.7, b_d, b_m, b_h, outline=True)

    # 护膝金属凸起亮脊
    if not is_back:
        kx, ky = int(round(knee[0])), int(round(knee[1]))
        kp = [(kx - 2, ky - 2), (kx + 2.5, ky - 1), (kx + 2, ky + 2), (kx - 1.5, ky + 1.5)]
        lib.draw_shaded_poly(canvas, kp, lib.IRON_DARK, lib.IRON_MID, lib.IRON_HIGH, lib.IRON_SPEC, outline=True)

    # 尖头暗铁战靴
    boot = [
        (heel[0] - 0.5, heel[1] - 2.2),
        (ankle[0] + 1.8, ankle[1] - 1.4),
        (toe[0] + 1.2, toe[1] + 0.4),
        (heel[0] - 0.6, heel[1] + 0.6),
    ]
    lib.draw_shaded_poly(canvas, boot, b_d, b_m, b_h, None if is_back else lib.IRON_SPEC, outline=True)


def draw_torso_and_tassets(canvas: Image.Image, hip, chest, lean_rad: float):
    """绘制暗铁胸甲、血红余烬肋纹、护腰铁裙甲与垂坠残破暗红战袍前摆。"""
    ux, uy = math.sin(lean_rad), -math.cos(lean_rad)   # 沿脊柱向上
    nx, ny = math.cos(lean_rad), math.sin(lean_rad)    # 指向前方（右）

    # 腰腹以下垂落的残破暗血红腰布（Tabard）
    tabard = [
        (hip[0] - nx * 3.5, hip[1] - 0.5),
        (hip[0] + nx * 4.5, hip[1] - 0.5),
        (hip[0] + nx * 5.2, hip[1] + 10.5),
        (hip[0] + nx * 1.4, hip[1] + 8.0),
        (hip[0] - nx * 2.4, hip[1] + 11.2),
    ]
    lib.draw_shaded_poly(canvas, tabard, lib.CLOTH_VOID, lib.CLOTH_DARK, lib.CLOTH_MID, lib.CLOTH_HIGH, outline=True)

    # 倒三角黑曜冷铁胸甲
    torso_poly = [
        (hip[0] - nx * 4.2, hip[1] + 1.0),
        (hip[0] + nx * 4.2, hip[1] + 1.0),
        (chest[0] + nx * 6.2, chest[1] - 1.5),
        (chest[0] + nx * 2.2, chest[1] - 4.2),
        (chest[0] - nx * 5.4, chest[1] - 2.6),
    ]
    lib.draw_shaded_poly(canvas, torso_poly, lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID, lib.IRON_HIGH, outline=True)

    # 胸口暗红余烬肋骨裂纹（跟灰烬死灵胸甲红肋纹遥相呼应，同世界观感爆表！）
    d = ImageDraw.Draw(canvas)
    for k, frac in enumerate((0.36, 0.58, 0.78)):
        mx = hip[0] + (chest[0] - hip[0]) * frac + nx * 1.6
        my = hip[1] + (chest[1] - hip[1]) * frac
        p_a = (mx - nx * 2.2, my + 0.5)
        p_b = (mx + nx * 2.4, my - 0.6)
        d.line([p_a, p_b], fill=lib.EMBER_RED if k == 1 else lib.EMBER_DEEP, width=1)

    # 护腰铁皮带 + 铜金/余烬带扣
    belt_l = (hip[0] - nx * 4.4, hip[1] + 0.2)
    belt_r = (hip[0] + nx * 4.6, hip[1] + 0.2)
    d.line([belt_l, belt_r], fill=lib.OUTLINE, width=2)
    bx, by = int(round(hip[0] + nx * 2.2)), int(round(hip[1]))
    if 1 <= bx < W - 1 and 1 <= by < H - 1:
        canvas.putpixel((bx, by), lib.EMBER_ORANGE)


def draw_gothic_skull_helm(canvas: Image.Image, neck, tilt_deg: float = 0.0, eye_glow: float = 0.4):
    """
    标志性「血墓剑骸」头雕：
    - 高耸尖顶哥特残破黑铁头盔（顶脊冷铁高光 + 后脑翘角残尖）；
    - 面甲下半部残裂，露出苍白古骨下颌与黑缝齿槽；
    - 漆黑眼窝深处灼烧两点血月猩红/炽金余烬瞳仁！
    """
    rad = math.radians(tilt_deg)
    ca, sa = math.cos(rad), math.sin(rad)

    def rot(dx: float, dy: float) -> tuple[float, float]:
        return (neck[0] + dx * ca - dy * sa, neck[1] + dx * sa + dy * ca)

    # 颈部暗影颈骨
    lib.draw_shaded_capsule(canvas, neck, rot(0.4, -3.0), 2.1, 1.8, lib.IRON_VOID, lib.BONE_DARK, lib.BONE_MID, outline=True)

    # 苍白下颌骨（从残破骑士面甲下方探出，极具亡灵战鬼气质）
    jaw = [rot(-2.0, -4.4), rot(4.4, -4.0), rot(3.9, -1.2), rot(0.0, -0.9), rot(-2.2, -2.3)]
    lib.draw_shaded_poly(canvas, jaw, lib.BONE_DARK, lib.BONE_MID, lib.BONE_HIGH, lib.BONE_SPEC, outline=True)

    # 锋利暗黑哥特残破战盔（斜削骑士顶脊 + 后掠双角残锋 + 锐利前突眉檐，杜绝圆润洋葱感！）
    helm = [
        rot(-5.0, -3.2),
        rot(-6.8, -7.8),    # 后脑尖锐铁刺尾脊
        rot(-4.0, -9.2),
        rot(-2.6, -12.6),   # 锋利前倾哥特尖冠
        rot(1.6, -10.2),
        rot(5.8, -7.0),     # 鹰喙式锋利眉檐
        rot(4.6, -4.4),
        rot(0.6, -4.0),
        rot(-2.4, -2.2),
    ]
    lib.draw_shaded_poly(canvas, helm, lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID, lib.IRON_SPEC, outline=True)

    # 头盔顶脊冷银金属反光 + 漆黑深邃眼眶阴影带
    d = ImageDraw.Draw(canvas)
    d.line([rot(-2.0, -11.4), rot(3.8, -7.4)], fill=lib.IRON_SPEC, width=1)
    visor = [rot(0.0, -7.0), rot(5.0, -6.5), rot(4.3, -4.2), rot(-0.2, -4.5)]
    d.polygon([(round(x), round(y)) for x, y in visor], fill=lib.OUTLINE)

    # 灼热猩红 / 炽金余烬双瞳（右前主眼 + 微弱侧眼）
    eye_col = lib.EMBER_GOLD if eye_glow > 0.75 else (lib.EMBER_ORANGE if eye_glow > 0.45 else lib.EMBER_RED)
    e1 = rot(3.3, -5.7)
    e2 = rot(1.5, -5.8)
    for ex, ey in (e1, e2):
        ix, iy = int(round(ex)), int(round(ey))
        if 1 <= ix < W - 1 and 1 <= iy < H - 1:
            canvas.putpixel((ix, iy), eye_col)
            if eye_glow > 0.65 and ix + 1 < W - 1:
                canvas.putpixel((ix + 1, iy), lib.EMBER_RED)

    # 下颌齿槽微刻线
    for dx_t in (1.5, 3.0):
        tx, ty = rot(dx_t, -2.5)
        ix, iy = int(round(tx)), int(round(ty))
        if 1 <= ix < W - 1 and 1 <= iy < H - 1:
            canvas.putpixel((ix, iy), lib.OUTLINE)


def draw_armored_arm(canvas: Image.Image, shoulder, hand, elbow_bend: float = 4.5, is_back: bool = False):
    """2-bone 简易 IK 计算肘部并绘制重甲骸骨臂 + 铁护手（大臂微露古骨暗节，小臂铁护腕）。"""
    mx = (shoulder[0] + hand[0]) * 0.5
    my = (shoulder[1] + hand[1]) * 0.5
    vx, vy = hand[0] - shoulder[0], hand[1] - shoulder[1]
    dist = max(1e-4, math.hypot(vx, vy))
    # 法向量决定手肘下弯/后弯方向
    nx, ny = -vy / dist, vx / dist
    elbow = (mx + nx * elbow_bend, my + ny * elbow_bend)

    if is_back:
        c_d, c_m, c_h = lib.IRON_VOID, lib.IRON_VOID, lib.IRON_DARK
        g_d, g_m, g_h = lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID
    else:
        c_d, c_m, c_h = lib.IRON_VOID, lib.BONE_DARK, lib.BONE_MID
        g_d, g_m, g_h = lib.IRON_DARK, lib.IRON_MID, lib.IRON_HIGH

    lib.draw_shaded_capsule(canvas, shoulder, elbow, 1.8, 1.5, c_d, c_m, c_h, outline=True)
    lib.draw_shaded_capsule(canvas, elbow, hand, 1.9, 1.7, g_d, g_m, g_h, outline=True)
    # 铁护手拳节
    hx, hy = int(round(hand[0])), int(round(hand[1]))
    gaunt = [(hx - 2, hy - 1.8), (hx + 2.2, hy - 1.5), (hx + 2.0, hy + 2.0), (hx - 1.8, hy + 1.8)]
    lib.draw_shaded_poly(canvas, gaunt, g_d, g_m, g_h, None if is_back else lib.IRON_SPEC, outline=True)


def draw_pauldron(canvas: Image.Image, shoulder: tuple[float, float]):
    """带哥特冷铁尖脊的宽层叠护肩（提升剪影辨识度，跟 Ash & 熔炉屠夫完全同源！）。"""
    sx, sy = shoulder
    poly = [
        (sx - 5.2, sy + 1.5),
        (sx - 5.8, sy - 3.0),
        (sx - 1.2, sy - 4.8),
        (sx + 4.0, sy - 2.6),
        (sx + 4.4, sy + 1.8),
        (sx - 0.5, sy + 3.2),
    ]
    lib.draw_shaded_poly(canvas, poly, lib.IRON_VOID, lib.IRON_DARK, lib.IRON_MID, lib.IRON_SPEC, outline=True)


def render_skeleton_pose(
    *,
    hip_dx: float = 0.0,
    hip_dy: float = 0.0,
    lean_deg: float = 10.0,
    head_tilt_deg: float = 0.0,
    l_thigh: float = 14.0,
    l_shin: float = -4.0,
    r_thigh: float = -12.0,
    r_shin: float = -16.0,
    front_is_left: bool = True,
    grip_rel: tuple[float, float] = (10.0, 4.0),
    sword_angle_deg: float = 24.0,
    sword_charge: float = 0.0,
    cloak_reach: float = 15.0,
    cloak_drop: float = 21.0,
    cloak_phase: float = 0.0,
    cloak_swing_x: float = 0.0,
    eye_glow: float = 0.45,
    elbow_bend_front: float = 4.5,
    elbow_bend_back: float = 3.5,
    sword_behind_body: bool = False,
    draw_sword: bool = True,
    smear_cfg: dict | None = None,
    lock_ground: bool = True,
) -> Image.Image:
    """
    核心全身装配渲染器：按严谨的 2.5D 遮挡层级绘制整只血墓剑骸，并自动脚底锁地至 GROUND_Y=72。
    """
    # 基础髋部与脚底预计算（先求脚底最低点，确保双脚永远严丝合缝踩在 y=72 上！）
    base_hip = (CENTER_X + hip_dx, 48.0 + hip_dy)
    lk, la, lh, lt = solve_leg((base_hip[0] + 1.2, base_hip[1]), l_thigh, l_shin)
    rk, ra, rh, rt = solve_leg((base_hip[0] - 1.2, base_hip[1]), r_thigh, r_shin)

    if lock_ground:
        max_foot_y = max(lh[1], lt[1], rh[1], rt[1]) + 0.6
        dy_fix = GROUND_Y - max_foot_y
        base_hip = (base_hip[0], base_hip[1] + dy_fix)
        lk, la, lh, lt = solve_leg((base_hip[0] + 1.2, base_hip[1]), l_thigh, l_shin)
        rk, ra, rh, rt = solve_leg((base_hip[0] - 1.2, base_hip[1]), r_thigh, r_shin)

    lean_rad = math.radians(lean_deg)
    chest = (base_hip[0] + math.sin(lean_rad) * 13.0, base_hip[1] - math.cos(lean_rad) * 13.0)
    neck = (chest[0] + math.sin(lean_rad) * 3.4, chest[1] - math.cos(lean_rad) * 3.4)
    front_sh = (chest[0] - 1.8, chest[1] - 0.5)
    back_sh = (chest[0] + 3.0, chest[1] - 0.8)

    grip = (chest[0] + grip_rel[0], chest[1] + grip_rel[1])
    rad_sw = math.radians(sword_angle_deg)
    back_hand = (grip[0] - math.cos(rad_sw) * 3.8, grip[1] - math.sin(rad_sw) * 3.8)

    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # 1. 残破暗血红披风（位于角色身后随风飘扬）
    lib.draw_tattered_cloak(
        canvas,
        shoulder=(chest[0] - 4.0, chest[1] - 2.0),
        back_reach=cloak_reach,
        drop=cloak_drop,
        phase=cloak_phase,
        wave_amp=2.6,
        swing_x=cloak_swing_x,
    )

    # 2. 若大剑高举在头后蓄力，放在躯干与后臂之间增强立体透视
    if draw_sword and sword_behind_body:
        lib.draw_pixel_sword(canvas, grip, sword_angle_deg, blade_len=29.0, blade_w=4.4, ember_charge=sword_charge)

    # 3. 后腿
    if front_is_left:
        draw_armored_leg(canvas, (base_hip[0] - 1.2, base_hip[1]), rk, rh, rt, is_back=True)
    else:
        draw_armored_leg(canvas, (base_hip[0] + 1.2, base_hip[1]), lk, lh, lt, is_back=True)

    # 4. 后臂（双手握大剑副手）
    draw_armored_arm(canvas, back_sh, back_hand, elbow_bend=elbow_bend_back, is_back=True)

    # 5. 躯干铁胸甲 + 暗血红垂摆腰布
    draw_torso_and_tassets(canvas, base_hip, chest, lean_rad)

    # 6. 前腿
    if front_is_left:
        draw_armored_leg(canvas, (base_hip[0] + 1.2, base_hip[1]), lk, lh, lt, is_back=False)
    else:
        draw_armored_leg(canvas, (base_hip[0] - 1.2, base_hip[1]), rk, rh, rt, is_back=False)

    # 7. 哥特尖顶残破铁盔 + 苍白颌骨 + 余烬双瞳
    draw_gothic_skull_helm(canvas, neck, tilt_deg=head_tilt_deg, eye_glow=eye_glow)

    # 8. 残破缺口双手大阔剑（常规位于身前）
    if draw_sword and not sword_behind_body:
        lib.draw_pixel_sword(canvas, grip, sword_angle_deg, blade_len=29.0, blade_w=4.4, ember_charge=sword_charge)

    # 9. 前臂 + 宽铁尖脊肩甲
    draw_armored_arm(canvas, front_sh, grip, elbow_bend=elbow_bend_front, is_back=False)
    draw_pauldron(canvas, front_sh)

    # 10. 最终整体锐利 1px 黑墨外轮廓收边
    canvas = lib.add_solid_outline(canvas, lib.OUTLINE, skip_bright_glow=True)

    # 11. 巨幅硬边像素 Smear 刀光层（叠加于角色之上，炽烈耀眼不被黑边压闷！）
    if smear_cfg is not None:
        smear = lib.draw_crescent_smear(W, H, **smear_cfg)
        canvas = Image.alpha_composite(canvas, smear)

    return canvas


def pack_strip(frames: list[Image.Image], path: Path):
    sheet = Image.new("RGBA", (W * len(frames), H), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        sheet.paste(fr, (i * W, 0), fr)
    sheet.save(path)


def build_idle8() -> list[Image.Image]:
    frames = []
    for i in range(8):
        ph = (i / 8.0) * math.tau
        breath = math.sin(ph)
        fr = render_skeleton_pose(
            hip_dy=breath * 0.7,
            lean_deg=9.0 + breath * 1.4,
            head_tilt_deg=breath * 2.0,
            l_thigh=15.0, l_shin=-5.0,
            r_thigh=-13.0, r_shin=-14.0,
            front_is_left=True,
            grip_rel=(8.5 + breath * 0.6, 5.2 + breath * 0.8),
            sword_angle_deg=26.0 + breath * 2.5,
            sword_charge=0.08 + 0.06 * (0.5 + 0.5 * breath),
            cloak_reach=15.0,
            cloak_drop=22.0,
            cloak_phase=ph,
            eye_glow=0.35 + 0.25 * (0.5 + 0.5 * math.sin(ph + 0.8)),
        )
        frames.append(fr)
    return frames


def build_walk8() -> list[Image.Image]:
    """Mixamo 真实人类 2D 动捕腿部曲线驱动的沉稳霸气拖剑前压步态！"""
    mocap = lib.load_mixamo_walk_angles(8)
    frames = []
    for i, m in enumerate(mocap):
        ph = (i / 8.0) * math.tau
        sway = math.sin(ph)
        fr = render_skeleton_pose(
            hip_dx=0.5,
            hip_dy=m["hip_bob"] * 0.5,
            lean_deg=m["lean_deg"] + 2.0,
            head_tilt_deg=-2.5 + sway * 1.5,
            l_thigh=m["l_thigh"],
            l_shin=m["l_shin"],
            r_thigh=m["r_thigh"],
            r_shin=m["r_shin"],
            front_is_left=m["front_is_left"],
            # 沉稳低姿前斜持大阔剑逼近（剑身干净亮在身前外侧，不挡迈步双腿且与 Idle 丝滑衔接！）
            grip_rel=(8.6 + sway * 1.4, 5.4 + abs(sway) * 0.8),
            sword_angle_deg=31.0 - sway * 5.0,
            sword_charge=0.14,
            cloak_reach=22.0 + sway * 1.8,
            cloak_drop=15.0,
            cloak_phase=ph * 1.0,
            eye_glow=0.52,
            elbow_bend_front=4.0,
            elbow_bend_back=3.0,
        )
        frames.append(fr)
    return frames


def build_attack12() -> list[Image.Image]:
    """
    12 帧电影级重剑蓄力劈斩（完全对标 NightBorne F9 慢蓄力 + 骤爆发 + 独立收招节奏）：
      - F0..F2 : 沉腰拧肩将大阔剑高举至头后蓄势
      - F3..F6 : 蓄力定格充能（剑身由猩红转炽金、双瞳暴亮、剑尖火星，0.39s 超清晰读招前摇！）
      - F7     : 【精确伤害判定帧！】弓步前跨 + 巨幅 225° 白金/炽金/猩红硬边 Smear 弧形大重劈！
      - F8     : 斩透定势 + 猩红余焰残弧 + 披风惯性前甩
      - F9..F11: 沉剑收刀回待机戒备
    """
    # 每帧精确关键姿态：(hip_dx, hip_dy, lean, head_tilt, l_th, l_sh, r_th, r_sh, grip_rel, sw_ang, charge, cloak_sw, eye, sw_behind, smear)
    specs = [
        # F0: 启动下沉，拉剑起手
        (-1.0, 1.0, 6.0, -3.0, 16, -8, -14, -18, (6.0, 1.5), -18.0, 0.18, -2.0, 0.55, False, None),
        # F1: 抬臂上举过胸
        (-2.5, 0.5, -2.0, -6.0, 12, -8, -18, -24, (3.5, -6.5), -78.0, 0.34, -4.5, 0.65, False, None),
        # F2: 高举过顶后拉
        (-4.0, 1.2, -9.0, -8.0, 8, -10, -22, -28, (-2.5, -11.5), -122.0, 0.52, -6.5, 0.78, True, None),
        # F3: 满蓄力定势 1（压低重心）
        (-4.8, 2.2, -13.0, -9.0, 6, -12, -25, -34, (-5.8, -12.0), -138.0, 0.70, -8.0, 0.88, True, None),
        # F4: 满蓄力定势 2（微微绷紧）
        (-5.2, 2.5, -15.0, -10.0, 5, -14, -27, -36, (-7.0, -11.6), -145.0, 0.84, -9.0, 0.95, True, None),
        # F5: 蓄力临界点（剑刃炽白赤红高能！）
        (-5.5, 2.6, -16.0, -10.0, 4, -15, -28, -38, (-7.6, -11.2), -149.0, 0.96, -9.5, 1.00, True, None),
        # F6: 爆发启动瞬前（踏步发力前倾）
        (-1.0, 1.8, 4.0, -4.0, 22, -8, -24, -30, (2.0, -10.5), -98.0, 1.00, -4.0, 1.00, False, None),
        # F7: ★★★ 爆发重劈帧！弓步猛踏 + 巨幅白金/炽金/血月猩红 Smear 弧光！
        (6.8, 2.2, 26.0, 8.0, 36, -6, -34, -36, (13.2, 6.0), 18.0, 1.00, 13.0, 1.00, False, {
            "center": (47.0, 44.0),
            "rx": 38.0,
            "ry": 32.0,
            "start_deg": -152.0,
            "end_deg": 52.0,
            "max_thickness": 15.5,
            "peak_t": 0.78,
            "fade_level": 1.0,
            "seed": 77,
        }),
        # F8: 斩透余威 + 猩红残弧消退
        (7.4, 2.4, 28.0, 10.0, 38, -8, -35, -36, (12.6, 8.4), 32.0, 0.60, 15.5, 0.80, False, {
            "center": (48.0, 45.0),
            "rx": 39.0,
            "ry": 32.5,
            "start_deg": -112.0,
            "end_deg": 55.0,
            "max_thickness": 9.8,
            "peak_t": 0.82,
            "fade_level": 0.56,
            "seed": 88,
        }),
        # F9: 独立收招 1（起身回拉）
        (4.8, 1.6, 20.0, 5.0, 28, -7, -26, -28, (10.5, 7.6), 31.0, 0.30, 8.0, 0.60, False, None),
        # F10: 独立收招 2（回正重心）
        (2.2, 0.8, 13.0, 2.0, 20, -6, -18, -20, (9.2, 6.4), 28.0, 0.16, 3.0, 0.48, False, None),
        # F11: 独立收招 3（回归待机戒备）
        (0.6, 0.2, 10.0, 0.5, 16, -5, -14, -15, (8.6, 5.5), 26.5, 0.10, 0.5, 0.40, False, None),
    ]

    frames = []
    for idx, sp in enumerate(specs):
        (hdx, hdy, lean, ht, lth, lsh, rth, rsh, grel, swa, chg, csw, eye, swb, sm) = sp
        fr = render_skeleton_pose(
            hip_dx=hdx, hip_dy=hdy, lean_deg=lean, head_tilt_deg=ht,
            l_thigh=lth, l_shin=lsh, r_thigh=rth, r_shin=rsh,
            front_is_left=True,
            grip_rel=grel, sword_angle_deg=swa, sword_charge=chg,
            cloak_reach=17.0, cloak_drop=19.0, cloak_phase=idx * 0.55, cloak_swing_x=csw,
            eye_glow=eye,
            elbow_bend_front=2.5 if idx in (2, 3, 4, 5, 7) else 4.5,
            elbow_bend_back=2.0 if idx in (2, 3, 4, 5, 7) else 3.5,
            sword_behind_body=swb,
            smear_cfg=sm,
        )
        # F4/F5 蓄力巅峰在剑尖点缀 2 颗炽金闪烁火星，增强读招质感
        if idx in (4, 5):
            d = ImageDraw.Draw(fr)
            sp_x = int(round(CENTER_X + hdx - 18 - (idx - 4) * 2))
            sp_y = int(round(19 + (idx - 4) * 1))
            for ox, oy, c in [(0, 0, lib.EMBER_WHITE), (2, -2, lib.EMBER_GOLD), (-2, 2, lib.EMBER_RED)]:
                if 1 <= sp_x + ox < W - 1 and 1 <= sp_y + oy < H - 1:
                    d.point((sp_x + ox, sp_y + oy), fill=c)
        frames.append(fr)
    return frames


def build_hurt5() -> list[Image.Image]:
    """5 帧利落受击硬直（含经典纯白闪影与猩红余韵，与 Necromancer / NightBorne 同款手感）。"""
    poses = [
        render_skeleton_pose(hip_dx=-2.5, lean_deg=-8.0, head_tilt_deg=-12.0, l_thigh=22, l_shin=-10, r_thigh=-18, r_shin=-24, grip_rel=(5.0, 7.0), sword_angle_deg=44.0, cloak_swing_x=-5.0, eye_glow=0.9),
        render_skeleton_pose(hip_dx=-4.5, lean_deg=-15.0, head_tilt_deg=-18.0, l_thigh=26, l_shin=-14, r_thigh=-22, r_shin=-28, grip_rel=(3.0, 8.5), sword_angle_deg=56.0, cloak_swing_x=-8.0, eye_glow=1.0),
        render_skeleton_pose(hip_dx=-3.8, lean_deg=-12.0, head_tilt_deg=-14.0, l_thigh=24, l_shin=-12, r_thigh=-20, r_shin=-26, grip_rel=(4.2, 8.0), sword_angle_deg=50.0, cloak_swing_x=-6.0, eye_glow=0.8),
        render_skeleton_pose(hip_dx=-1.8, lean_deg=-2.0, head_tilt_deg=-5.0, l_thigh=18, l_shin=-7, r_thigh=-16, r_shin=-18, grip_rel=(6.8, 6.4), sword_angle_deg=36.0, cloak_swing_x=-2.5, eye_glow=0.5),
        render_skeleton_pose(hip_dx=-0.4, lean_deg=6.0, head_tilt_deg=-1.0, l_thigh=15, l_shin=-5, r_thigh=-13, r_shin=-14, grip_rel=(8.2, 5.6), sword_angle_deg=28.0, cloak_swing_x=-0.5, eye_glow=0.4),
    ]
    poses[1] = lib.apply_hurt_flash(poses[1], "white")
    poses[2] = lib.apply_hurt_flash(poses[2], "crimson")
    return poses


def build_death12() -> list[Image.Image]:
    """
    12 帧史诗级「甲骨裂红 + 像素余烬化灰上浮消散」死亡动画：
      - F0..F2 : 遭致命一击后仰 -> 耀眼白闪 -> 俯跪盔甲龟裂迸红缝、阔剑松脱坠落
      - F3..F11: 9 帧高精度像素溶解化灰，边缘炽金猩红点燃并化作灰烬火星向上飘散！
    """
    p0 = render_skeleton_pose(
        hip_dx=-2.0, lean_deg=-14.0, head_tilt_deg=-18.0,
        l_thigh=22, l_shin=-12, r_thigh=-20, r_shin=-26,
        grip_rel=(4.5, 7.5), sword_angle_deg=54.0, cloak_swing_x=-7.0, eye_glow=1.0,
    )
    p1 = render_skeleton_pose(
        hip_dx=-3.2, hip_dy=2.0, lean_deg=-18.0, head_tilt_deg=-22.0,
        l_thigh=28, l_shin=-20, r_thigh=-22, r_shin=-34,
        grip_rel=(2.5, 9.5), sword_angle_deg=68.0, cloak_swing_x=-9.0, eye_glow=1.0,
    )
    p2 = render_skeleton_pose(
        hip_dx=-1.5, hip_dy=4.5, lean_deg=20.0, head_tilt_deg=18.0,
        l_thigh=38, l_shin=-42, r_thigh=-18, r_shin=-56,
        grip_rel=(11.5, 14.0), sword_angle_deg=10.0, sword_charge=0.55,
        cloak_drop=18.0, cloak_swing_x=5.0, eye_glow=0.9,
    )
    return lib.make_ash_dissolve_frames([p0, p1, p2], n_dissolve_frames=9, seed=314)


def build_preview_sheet(idle, walk, attack, hurt, death):
    """在真实 Style B1 玄武石板地面上拼一张 3x 精审接触表（同时把 Ash / 灰烬死灵 / 血月狂战魔 摆旁边直接比质感！）。"""
    road = Image.open(ROOT / "Assets" / "Sprites" / "Environment" / "Cemetery" / "road_25d_tile.png").convert("RGBA")
    ash_f0 = Image.open(ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle8.png").convert("RGBA").crop((0, 0, 96, 96))
    necro_f0 = Image.open(OUT_DIR / "necro_idle8.png").convert("RGBA").crop((0, 0, 112, 116))
    nb_f0 = Image.open(OUT_DIR / "nightborne_idle9.png").convert("RGBA").crop((0, 0, 84, 80))

    cw, ch = 512, 310
    canvas = Image.new("RGBA", (cw, ch), (18, 15, 24, 255))
    canvas.paste(road.crop((0, 0, cw, 232)), (0, 0))
    canvas.paste(road.crop((0, 120, cw, 198)), (0, 232))
    draw = ImageDraw.Draw(canvas)

    rows_y = [92, 196, 294]
    for ry in rows_y:
        draw.line([(0, ry), (cw, ry)], fill=(255, 220, 120, 75))

    def paste_s(im, scale, foot_y, x_center, floor_y):
        nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
        s = im.resize((nw, nh), Image.NEAREST)
        canvas.paste(s, (x_center - nw // 2, floor_y - round(foot_y * scale)), s)

    # Row 1: 同框画风与身高标尺！Ash | 新血墓剑骸 Idle | Walk F1 | Walk F5 | 灰烬死灵 | 血月狂战魔
    paste_s(ash_f0, 0.62, 90, 44, rows_y[0])
    paste_s(idle[0], 0.88, 72, 122, rows_y[0])
    paste_s(walk[1], 0.88, 72, 200, rows_y[0])
    paste_s(walk[5], 0.88, 72, 278, rows_y[0])
    paste_s(necro_f0, 0.85, 108, 366, rows_y[0])
    paste_s(nb_f0, 1.25, 64, 452, rows_y[0])

    # Row 2: 12 帧重剑劈斩关键帧 (F2 起剑 | F5 蓄力巅峰 | F7 巨幅 Smear 爆发! | F8 残焰余弧 | F10 收刀)
    for k, fi in enumerate((2, 5, 7, 8, 10)):
        paste_s(attack[fi], 0.88, 72, 56 + k * 100, rows_y[1])

    # Row 3: 受击与死亡化灰关键帧 (Hurt F1白闪 | Death F2裂甲 | Death F4 | Death F6 | Death F8 飘散)
    paste_s(hurt[1], 0.88, 72, 56, rows_y[2])
    for k, fi in enumerate((2, 4, 6, 8)):
        paste_s(death[fi], 0.88, 72, 156 + k * 90, rows_y[2])

    out_prev = PREVIEW_DIR / "blood_skeleton_qa_3x.png"
    canvas.resize((cw * 3, ch * 3), Image.NEAREST).save(out_prev)
    print("OK! QA preview saved:", out_prev)


def main():
    idle = build_idle8()
    walk = build_walk8()
    attack = build_attack12()
    hurt = build_hurt5()
    death = build_death12()

    pack_strip(idle, OUT_DIR / "reaper_skel_idle8.png")
    pack_strip(walk, OUT_DIR / "reaper_skel_walk8.png")
    pack_strip(attack, OUT_DIR / "reaper_skel_attack12.png")
    pack_strip(hurt, OUT_DIR / "reaper_skel_hurt5.png")
    pack_strip(death, OUT_DIR / "reaper_skel_death12.png")

    build_preview_sheet(idle, walk, attack, hurt, death)
    print("OK! Built 5 Blood Crypt Skeleton sheets in:", OUT_DIR)


if __name__ == "__main__":
    main()
