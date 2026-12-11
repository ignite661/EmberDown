"""
EmberDown 3D -> 32-bit 硬像素工作流验证样板（在 Blender 5.2.4 内部运行）：
- 用纯代码构建低模可动「灰烬 (Ash)」人偶（士官长哑光战术头盔 + 发光琥珀面甲 + 炭黑兜帽 + 5 节错拍猩红余烬围巾 + 分片风衣摆 + 完整四肢关节 + M4A1 / M9 匕首）；
- 现场烘焙 2 套彻底告别“小碎步 / 鸭子划水”的标杆动作：
  1. ash_run_6f   : 6 帧低重心前倾战术大跨步冲刺（含围巾/衣摆错拍滞后！）
  2. ash_slash_8f : 4 帧全身拧腰踏步 M9 军刺斩 + 4 帧独立收招回待机（对标 blue蓝云cloud 出招/收招分离！）
"""

import math
import os
import sys
from pathlib import Path

import bpy
from mathutils import Euler, Vector

THIS_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(THIS_DIR))

from blender_pixel_common import (
    make_cel_material,
    reset_scene,
    rgb255,
    setup_pixel_camera_and_lights,
)


def make_box(name, size, loc, parent, mat, rot=(0, 0, 0), bevel_width=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = (size[0], size[1], size[2])
    bpy.ops.object.transform_apply(scale=True)
    if bevel_width > 0.0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel_width
        mod.segments = 1
    obj.parent = parent
    obj.location = loc
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    return obj


def make_pivot(name, loc, parent=None):
    empty = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(empty)
    empty.parent = parent
    empty.location = loc
    return empty


def build_ash_rig():
    """构建带完整层次关节的极简低模「灰烬」人偶（面向 +X，总高 ~1.72，脚底 Z=0）。"""
    mats = {
        "armor": make_cel_material("AshArmor", rgb255(28, 30, 42), rgb255(46, 52, 68), rgb255(78, 88, 110)),
        "armor_far": make_cel_material("AshArmorFar", rgb255(20, 21, 32), rgb255(32, 36, 50), rgb255(52, 58, 76)),
        "hood": make_cel_material("AshHood", rgb255(22, 22, 30), rgb255(36, 38, 48), rgb255(60, 64, 78)),
        "helmet": make_cel_material("AshHelmet", rgb255(34, 38, 48), rgb255(62, 70, 84), rgb255(104, 116, 134)),
        "visor": make_cel_material("AshVisor", rgb255(255, 160, 30), rgb255(255, 188, 52), rgb255(255, 224, 96), emissive=True, emissive_strength=1.25),
        "scarf": make_cel_material("AshScarf", rgb255(112, 20, 30), rgb255(184, 38, 44), rgb255(232, 74, 52)),
        "scarf_tip": make_cel_material("AshScarfTip", rgb255(214, 72, 28), rgb255(246, 134, 38), rgb255(255, 206, 74), emissive=True, emissive_strength=1.15),
        "boot": make_cel_material("AshBoot", rgb255(20, 18, 26), rgb255(38, 36, 48), rgb255(68, 66, 82)),
        "gun": make_cel_material("AshGun", rgb255(24, 26, 32), rgb255(54, 60, 70), rgb255(98, 108, 122)),
        "blade": make_cel_material("AshBlade", rgb255(140, 154, 174), rgb255(208, 222, 238), rgb255(255, 255, 255), emissive=True, emissive_strength=1.1),
    }

    p = {}
    # 根控制点（脚底中心）
    p["root"] = make_pivot("Root", (0.0, 0.0, 0.0))
    # 骨盆/重心（站立高度 Z = 0.86）
    p["pelvis"] = make_pivot("Pelvis", (0.0, 0.0, 0.86), p["root"])
    make_box("PelvisMesh", (0.28, 0.34, 0.16), (0.0, 0.0, 0.0), p["pelvis"], mats["armor"], bevel_width=0.02)

    # 躯干（从骨盆向上）
    p["torso"] = make_pivot("Torso", (0.0, 0.0, 0.08), p["pelvis"])
    make_box("ChestMesh", (0.32, 0.40, 0.44), (0.02, 0.0, 0.24), p["torso"], mats["armor"], bevel_width=0.03)
    make_box("ChestPlate", (0.35, 0.36, 0.20), (0.04, 0.0, 0.32), p["torso"], mats["helmet"], bevel_width=0.02)
    make_box("CollarScarf", (0.36, 0.40, 0.11), (0.0, 0.0, 0.46), p["torso"], mats["scarf"], bevel_width=0.02)

    # 风衣后摆（挂在骨盆后侧，带延迟摆动）
    p["coat_l"] = make_pivot("CoatTailNear", (-0.11, -0.10, -0.02), p["pelvis"])
    make_box("CoatNearMesh", (0.20, 0.18, 0.44), (-0.06, 0.0, -0.22), p["coat_l"], mats["hood"], rot=(0, 0.18, 0), bevel_width=0.015)
    p["coat_r"] = make_pivot("CoatTailFar", (-0.11, 0.10, -0.02), p["pelvis"])
    make_box("CoatFarMesh", (0.20, 0.18, 0.44), (-0.06, 0.0, -0.22), p["coat_r"], mats["armor_far"], rot=(0, 0.22, 0), bevel_width=0.015)

    # 头部（士官长全包战术头盔 + 发光琥珀面甲 + 兜帽）
    p["head"] = make_pivot("Head", (0.02, 0.0, 0.50), p["torso"])
    make_box("HelmetMain", (0.34, 0.32, 0.33), (0.02, 0.0, 0.16), p["head"], mats["helmet"], bevel_width=0.05)
    make_box("HelmetJaw", (0.30, 0.26, 0.12), (0.06, 0.0, 0.06), p["head"], mats["armor"], bevel_width=0.02)
    make_box("HelmetVisor", (0.14, 0.29, 0.11), (0.14, 0.0, 0.18), p["head"], mats["visor"], bevel_width=0.015)
    # 炭黑兜帽包裹头顶与后脑，标志剪影！
    make_box("HoodTop", (0.38, 0.38, 0.10), (-0.02, 0.0, 0.31), p["head"], mats["hood"], rot=(0, -0.10, 0), bevel_width=0.025)
    make_box("HoodBack", (0.16, 0.38, 0.34), (-0.15, 0.0, 0.15), p["head"], mats["hood"], rot=(0, 0.16, 0), bevel_width=0.025)

    # 5 节错拍飘动猩红余烬围巾（挂在后颈，尾端带余烬发光尖端！）
    scarf_parent = p["torso"]
    scarf_pos = (-0.15, -0.04, 0.45)
    p["scarf"] = []
    seg_lens = [0.22, 0.22, 0.20, 0.18, 0.16]
    for idx, slen in enumerate(seg_lens):
        sp = make_pivot(f"Scarf_{idx}", scarf_pos if idx == 0 else (-seg_lens[idx - 1] * 0.92, 0.0, 0.0), scarf_parent)
        mat = mats["scarf_tip"] if idx >= 3 else mats["scarf"]
        width = 0.14 - idx * 0.012
        thick = 0.08 - idx * 0.008
        make_box(f"ScarfMesh_{idx}", (slen, width, thick), (-slen * 0.5, 0.0, 0.0), sp, mat, bevel_width=0.01)
        p["scarf"].append(sp)
        scarf_parent = sp

    # 双腿（近侧 Near = -Y 镜头侧，远侧 Far = +Y 暗色调区分左右腿！）
    for tag, y_off, mat_leg in [("leg_n", -0.12, mats["armor"]), ("leg_f", 0.12, mats["armor_far"])]:
        hip = make_pivot(f"Hip_{tag}", (0.0, y_off, -0.02), p["pelvis"])
        make_box(f"Thigh_{tag}", (0.19, 0.17, 0.44), (0.0, 0.0, -0.22), hip, mat_leg, bevel_width=0.025)
        knee = make_pivot(f"Knee_{tag}", (0.0, 0.0, -0.42), hip)
        make_box(f"KneePad_{tag}", (0.17, 0.16, 0.11), (0.04, 0.0, -0.02), knee, mats["helmet"], bevel_width=0.015)
        make_box(f"Shin_{tag}", (0.16, 0.15, 0.40), (0.0, 0.0, -0.20), knee, mat_leg, bevel_width=0.02)
        make_box(f"Boot_{tag}", (0.28, 0.17, 0.13), (0.06, 0.0, -0.39), knee, mats["boot"], bevel_width=0.02)
        p[f"{tag}_hip"] = hip
        p[f"{tag}_knee"] = knee

    # 双臂（近侧 Near = -Y 主手持武器，远侧 Far = +Y 副手托枪/平衡）
    for tag, y_off, mat_arm in [("arm_n", -0.25, mats["armor"]), ("arm_f", 0.25, mats["armor_far"])]:
        sh = make_pivot(f"Shoulder_{tag}", (0.01, y_off, 0.40), p["torso"])
        make_box(f"Pauldron_{tag}", (0.20, 0.16, 0.16), (0.0, 0.0, 0.0), sh, mats["helmet"], bevel_width=0.025)
        make_box(f"UpperArm_{tag}", (0.14, 0.13, 0.30), (0.0, 0.0, -0.15), sh, mat_arm, bevel_width=0.02)
        el = make_pivot(f"Elbow_{tag}", (0.0, 0.0, -0.29), sh)
        make_box(f"ForeArm_{tag}", (0.13, 0.12, 0.30), (0.0, 0.0, -0.14), el, mat_arm, bevel_width=0.02)
        hand = make_pivot(f"Hand_{tag}", (0.0, 0.0, -0.28), el)
        make_box(f"Glove_{tag}", (0.12, 0.11, 0.11), (0.02, 0.0, -0.02), hand, mats["boot"], bevel_width=0.015)
        p[f"{tag}_sh"] = sh
        p[f"{tag}_el"] = el
        p[f"{tag}_hand"] = hand

    # 武器 1：M4A1 步枪（挂在近侧手）
    rifle = make_pivot("RifleRoot", (0.08, 0.04, 0.0), p["arm_n_hand"])
    make_box("RifleBody", (0.56, 0.08, 0.12), (0.16, 0.0, 0.04), rifle, mats["gun"], bevel_width=0.01)
    make_box("RifleBarrel", (0.34, 0.05, 0.05), (0.56, 0.0, 0.06), rifle, mats["helmet"], bevel_width=0.005)
    make_box("RifleStock", (0.22, 0.07, 0.11), (-0.18, 0.0, 0.03), rifle, mats["boot"], bevel_width=0.01)
    make_box("RifleMag", (0.08, 0.06, 0.18), (0.22, 0.0, -0.09), rifle, mats["boot"], rot=(0, -0.22, 0), bevel_width=0.008)
    p["rifle"] = rifle

    # 武器 2：M9 战术军刺（挂在近侧手，近战模式启用）
    knife = make_pivot("KnifeRoot", (0.04, 0.0, -0.02), p["arm_n_hand"])
    make_box("KnifeHandle", (0.14, 0.05, 0.06), (0.0, 0.0, 0.0), knife, mats["boot"], bevel_width=0.008)
    make_box("KnifeGuard", (0.04, 0.07, 0.11), (0.08, 0.0, 0.0), knife, mats["helmet"], bevel_width=0.005)
    make_box("KnifeBlade", (0.38, 0.04, 0.09), (0.28, 0.0, 0.01), knife, mats["blade"], bevel_width=0.005)
    p["knife"] = knife

    return p


def set_hidden(pivot, hidden: bool):
    pivot.hide_render = hidden
    for ch in pivot.children_recursive:
        ch.hide_render = hidden


def rot_deg(rx=0.0, ry=0.0, rz=0.0):
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ")


def apply_pose(p, pose: dict):
    """将一套精准骨骼姿态应用到灰烬低模骨架上。"""
    p["pelvis"].location = pose.get("pelvis_loc", (0.0, 0.0, 0.86))
    p["pelvis"].rotation_euler = rot_deg(*pose.get("pelvis_rot", (0.0, 0.0, 0.0)))
    p["torso"].rotation_euler = rot_deg(*pose.get("torso_rot", (0.0, 0.0, 0.0)))
    p["head"].rotation_euler = rot_deg(*pose.get("head_rot", (0.0, 0.0, 0.0)))

    p["leg_n_hip"].rotation_euler = rot_deg(*pose.get("leg_n_hip", (0.0, 0.0, 0.0)))
    p["leg_n_knee"].rotation_euler = rot_deg(*pose.get("leg_n_knee", (0.0, 0.0, 0.0)))
    p["leg_f_hip"].rotation_euler = rot_deg(*pose.get("leg_f_hip", (0.0, 0.0, 0.0)))
    p["leg_f_knee"].rotation_euler = rot_deg(*pose.get("leg_f_knee", (0.0, 0.0, 0.0)))

    p["arm_n_sh"].rotation_euler = rot_deg(*pose.get("arm_n_sh", (0.0, 0.0, 0.0)))
    p["arm_n_el"].rotation_euler = rot_deg(*pose.get("arm_n_el", (0.0, 0.0, 0.0)))
    p["arm_f_sh"].rotation_euler = rot_deg(*pose.get("arm_f_sh", (0.0, 0.0, 0.0)))
    p["arm_f_el"].rotation_euler = rot_deg(*pose.get("arm_f_el", (0.0, 0.0, 0.0)))

    coat_ang = pose.get("coat_ry", 15.0)
    p["coat_l"].rotation_euler = rot_deg(0.0, coat_ang, 0.0)
    p["coat_r"].rotation_euler = rot_deg(0.0, coat_ang + 8.0, 0.0)

    # 5 节行波围巾（错拍滞后动势！）
    scarf_base = pose.get("scarf_base", -8.0)
    scarf_wave = pose.get("scarf_wave", 0.0)
    scarf_amp = pose.get("scarf_amp", 14.0)
    for idx, sp in enumerate(p["scarf"]):
        ang = (scarf_base if idx == 0 else 0.0) + math.sin(scarf_wave - idx * 0.95) * scarf_amp
        sp.rotation_euler = rot_deg(0.0, ang, 0.0)

    p["rifle"].rotation_euler = rot_deg(*pose.get("rifle_rot", (0.0, 0.0, 0.0)))
    p["knife"].rotation_euler = rot_deg(*pose.get("knife_rot", (0.0, 0.0, 0.0)))


def render_pose_sequence(scene, p, poses: list[dict], out_dir: Path, prefix: str, show_rifle: bool, show_knife: bool):
    out_dir.mkdir(parents=True, exist_ok=True)
    set_hidden(p["rifle"], not show_rifle)
    set_hidden(p["knife"], not show_knife)

    paths = []
    for i, pose in enumerate(poses):
        apply_pose(p, pose)
        bpy.context.view_layer.update()
        fp = out_dir / f"{prefix}_{i:02d}.png"
        scene.render.filepath = str(fp)
        bpy.ops.render.render(write_still=True)
        paths.append(fp)
    return paths


def main():
    out_raw = Path(sys.argv[-1])
    scene = reset_scene()
    # 2.5D 标志性立体 3/4 视角（偏向镜头 18° 展示双肩与枪械厚度，正交无畸变！）
    setup_pixel_camera_and_lights(scene, ortho_scale=2.50, target_z=0.92, yaw_deg=-18.0, pitch_deg=7.0)
    p = build_ash_rig()

    # ==================== 动作 1：6 帧士兵低重心大跨步疾跑（彻底告别小碎步！） ====================
    # 对标 blue蓝云cloud 6 帧奔跑循环：F0 近腿迈出着地 -> F1 压低缓冲 -> F2 蹬地腾空 -> F3 远腿迈出着地 -> F4 压低缓冲 -> F5 蹬地腾空
    # 记住坐标系：hip rot_y < 0 向前迈腿，> 0 向后蹬腿；knee rot_y > 0 向后弯膝！
    run_6f = [
        # F0: 近腿大步前跨着地，远腿向后大跨度伸展（剪刀步拉满！）
        {
            "pelvis_loc": (0.02, 0.0, 0.78), "pelvis_rot": (0, 8, -10),
            "torso_rot": (0, 22, -6), "head_rot": (0, -18, 8),
            "leg_n_hip": (0, -56, 0), "leg_n_knee": (0, 24, 0),
            "leg_f_hip": (0, 50, 0),  "leg_f_knee": (0, 38, 0),
            "arm_n_sh": (0, 26, 0),   "arm_n_el": (0, -76, 0),
            "arm_f_sh": (0, -28, 0),  "arm_f_el": (0, -68, 0),
            "rifle_rot": (0, 24, 10), "coat_ry": 44,
            "scarf_base": -12, "scarf_wave": 0.0, "scarf_amp": 16,
        },
        # F1: 重心压低到最低点，近腿承重微曲，远腿折叠前收
        {
            "pelvis_loc": (0.04, 0.0, 0.71), "pelvis_rot": (0, 10, -4),
            "torso_rot": (0, 25, -4), "head_rot": (0, -20, 6),
            "leg_n_hip": (0, -14, 0), "leg_n_knee": (0, 34, 0),
            "leg_f_hip": (0, 12, 0),  "leg_f_knee": (0, 96, 0),
            "arm_n_sh": (0, 30, 0),   "arm_n_el": (0, -80, 0),
            "arm_f_sh": (0, -24, 0),  "arm_f_el": (0, -72, 0),
            "rifle_rot": (0, 22, 10), "coat_ry": 36,
            "scarf_base": -6, "scarf_wave": 1.05, "scarf_amp": 16,
        },
        # F2: 近腿猛力后蹬，全身腾空前冲，远腿高抬膝准备前迈！
        {
            "pelvis_loc": (0.06, 0.0, 0.85), "pelvis_rot": (0, 12, 8),
            "torso_rot": (0, 24, 2), "head_rot": (0, -19, 2),
            "leg_n_hip": (0, 42, 0),  "leg_n_knee": (0, 18, 0),
            "leg_f_hip": (0, -64, 0), "leg_f_knee": (0, 74, 0),
            "arm_n_sh": (0, 24, 0),   "arm_n_el": (0, -74, 0),
            "arm_f_sh": (0, -30, 0),  "arm_f_el": (0, -66, 0),
            "rifle_rot": (0, 26, 10), "coat_ry": 52,
            "scarf_base": -16, "scarf_wave": 2.1, "scarf_amp": 18,
        },
        # F3: 远腿大步前跨着地，近腿后方大跨度伸展（反向剪刀步拉满！）
        {
            "pelvis_loc": (0.02, 0.0, 0.78), "pelvis_rot": (0, 8, 10),
            "torso_rot": (0, 22, 6), "head_rot": (0, -18, -4),
            "leg_f_hip": (0, -56, 0), "leg_f_knee": (0, 24, 0),
            "leg_n_hip": (0, 50, 0),  "leg_n_knee": (0, 38, 0),
            "arm_n_sh": (0, 28, 0),   "arm_n_el": (0, -78, 0),
            "arm_f_sh": (0, -32, 0),  "arm_f_el": (0, -70, 0),
            "rifle_rot": (0, 23, 10), "coat_ry": 44,
            "scarf_base": -10, "scarf_wave": 3.14, "scarf_amp": 16,
        },
        # F4: 远腿承重压低，近腿折叠快速前甩
        {
            "pelvis_loc": (0.04, 0.0, 0.71), "pelvis_rot": (0, 10, 4),
            "torso_rot": (0, 25, 2), "head_rot": (0, -20, 0),
            "leg_f_hip": (0, -14, 0), "leg_f_knee": (0, 34, 0),
            "leg_n_hip": (0, 12, 0),  "leg_n_knee": (0, 96, 0),
            "arm_n_sh": (0, 26, 0),   "arm_n_el": (0, -82, 0),
            "arm_f_sh": (0, -26, 0),  "arm_f_el": (0, -74, 0),
            "rifle_rot": (0, 21, 10), "coat_ry": 36,
            "scarf_base": -6, "scarf_wave": 4.2, "scarf_amp": 16,
        },
        # F5: 远腿猛力后蹬腾空，近腿高抬膝冲刺！
        {
            "pelvis_loc": (0.06, 0.0, 0.85), "pelvis_rot": (0, 12, -8),
            "torso_rot": (0, 24, -4), "head_rot": (0, -19, 4),
            "leg_f_hip": (0, 42, 0),  "leg_f_knee": (0, 18, 0),
            "leg_n_hip": (0, -64, 0), "leg_n_knee": (0, 74, 0),
            "arm_n_sh": (0, 22, 0),   "arm_n_el": (0, -76, 0),
            "arm_f_sh": (0, -30, 0),  "arm_f_el": (0, -66, 0),
            "rifle_rot": (0, 25, 10), "coat_ry": 52,
            "scarf_base": -16, "scarf_wave": 5.25, "scarf_amp": 18,
        },
    ]

    # ==================== 动作 2：4 帧全身拧腰踏步军刺斩 + 4 帧独立收招（彻底干掉鸭子划水！） ====================
    slash_8f = [
        # F0 [出招1 - 蓄势拧腰]: 全身压低向后拧紧，持刀臂高举回拉蓄力，重心压在后脚！
        {
            "pelvis_loc": (-0.12, 0.0, 0.76), "pelvis_rot": (0, -6, -24),
            "torso_rot": (0, -12, -32), "head_rot": (0, 10, 38),
            "leg_n_hip": (0, -30, 0), "leg_n_knee": (0, 38, 0),
            "leg_f_hip": (0, 22, 0),  "leg_f_knee": (0, 36, 0),
            "arm_n_sh": (-35, 118, -28), "arm_n_el": (0, -52, 0),
            "arm_f_sh": (15, -55, 20),   "arm_f_el": (0, -75, 0),
            "knife_rot": (0, 25, 0), "coat_ry": 10,
            "scarf_base": 8, "scarf_wave": 0.4, "scarf_amp": 10,
        },
        # F1 [出招2 - 爆发劈斩!]: 猛烈前踏一大步，腰胯剧烈前拧 70°，整条手臂带刃狂暴前扫！（后处理加超大纯白新月刀光！）
        {
            "pelvis_loc": (0.20, 0.0, 0.70), "pelvis_rot": (0, 18, 28),
            "torso_rot": (0, 28, 36), "head_rot": (0, -24, -40),
            "leg_n_hip": (0, -60, 0), "leg_n_knee": (0, 56, 0),
            "leg_f_hip": (0, 48, 0),  "leg_f_knee": (0, 14, 0),
            "arm_n_sh": (20, -108, 34), "arm_n_el": (0, -18, 0),
            "arm_f_sh": (-20, 52, -25), "arm_f_el": (0, -58, 0),
            "knife_rot": (0, -15, 0), "coat_ry": 58,
            "scarf_base": -22, "scarf_wave": 1.8, "scarf_amp": 20,
        },
        # F2 [出招3 - 斩过极点]: 刀锋斜劈至左下方极点，躯干极度前倾压低，围巾与衣摆慢半拍向前甩动！
        {
            "pelvis_loc": (0.24, 0.0, 0.68), "pelvis_rot": (0, 20, 36),
            "torso_rot": (0, 30, 42), "head_rot": (0, -26, -46),
            "leg_n_hip": (0, -64, 0), "leg_n_knee": (0, 62, 0),
            "leg_f_hip": (0, 52, 0),  "leg_f_knee": (0, 14, 0),
            "arm_n_sh": (36, -54, 48), "arm_n_el": (0, -24, 0),
            "arm_f_sh": (-24, 62, -28), "arm_f_el": (0, -65, 0),
            "knife_rot": (0, -35, 0), "coat_ry": 64,
            "scarf_base": -30, "scarf_wave": 2.9, "scarf_amp": 22,
        },
        # F3 [出招4 - 定格余势]: 干脆 1 帧力量定格，前脚微弹卸力，围巾继续前飘
        {
            "pelvis_loc": (0.22, 0.0, 0.71), "pelvis_rot": (0, 16, 32),
            "torso_rot": (0, 26, 38), "head_rot": (0, -22, -40),
            "leg_n_hip": (0, -58, 0), "leg_n_knee": (0, 54, 0),
            "leg_f_hip": (0, 48, 0),  "leg_f_knee": (0, 18, 0),
            "arm_n_sh": (32, -46, 44), "arm_n_el": (0, -32, 0),
            "arm_f_sh": (-20, 55, -24), "arm_f_el": (0, -68, 0),
            "knife_rot": (0, -30, 0), "coat_ry": 50,
            "scarf_base": -24, "scarf_wave": 3.7, "scarf_amp": 18,
        },
        # F4 [收招1]: 前脚蹬回，腰部开始回正，刀锋顺势上提收招
        {
            "pelvis_loc": (0.14, 0.0, 0.76), "pelvis_rot": (0, 10, 20),
            "torso_rot": (0, 18, 22), "head_rot": (0, -14, -24),
            "leg_n_hip": (0, -44, 0), "leg_n_knee": (0, 42, 0),
            "leg_f_hip": (0, 36, 0),  "leg_f_knee": (0, 22, 0),
            "arm_n_sh": (16, -24, 24), "arm_n_el": (0, -56, 0),
            "arm_f_sh": (-12, 32, -12), "arm_f_el": (0, -68, 0),
            "knife_rot": (0, -15, 0), "coat_ry": 34,
            "scarf_base": -14, "scarf_wave": 4.4, "scarf_amp": 14,
        },
        # F5 [收招2]: 重心平稳回落中央，双腿收回战斗站姿
        {
            "pelvis_loc": (0.06, 0.0, 0.81), "pelvis_rot": (0, 5, 8),
            "torso_rot": (0, 10, 8), "head_rot": (0, -8, -8),
            "leg_n_hip": (0, -28, 0), "leg_n_knee": (0, 28, 0),
            "leg_f_hip": (0, 24, 0),  "leg_f_knee": (0, 24, 0),
            "arm_n_sh": (4, -8, 10),   "arm_n_el": (0, -76, 0),
            "arm_f_sh": (-4, 8, -4),   "arm_f_el": (0, -72, 0),
            "knife_rot": (0, 0, 0), "coat_ry": 22,
            "scarf_base": -6, "scarf_wave": 5.1, "scarf_amp": 11,
        },
        # F6 [收招3]: 躯干站稳、刀归戒备位，围巾与衣摆慢半拍回摆
        {
            "pelvis_loc": (0.01, 0.0, 0.84), "pelvis_rot": (0, 2, 2),
            "torso_rot": (0, 6, 2), "head_rot": (0, -4, -2),
            "leg_n_hip": (0, -18, 0), "leg_n_knee": (0, 18, 0),
            "leg_f_hip": (0, 18, 0),  "leg_f_knee": (0, 20, 0),
            "arm_n_sh": (0, 6, 4),    "arm_n_el": (0, -86, 0),
            "arm_f_sh": (0, -10, 0),  "arm_f_el": (0, -70, 0),
            "knife_rot": (0, 10, 0), "coat_ry": 14,
            "scarf_base": -2, "scarf_wave": 5.7, "scarf_amp": 9,
        },
        # F7 [收招4 - 回归待机]: 完整落定戒备待机态，可无缝接回 Idle！
        {
            "pelvis_loc": (0.0, 0.0, 0.85), "pelvis_rot": (0, 2, 0),
            "torso_rot": (0, 5, 0), "head_rot": (0, -4, 0),
            "leg_n_hip": (0, -16, 0), "leg_n_knee": (0, 16, 0),
            "leg_f_hip": (0, 16, 0),  "leg_f_knee": (0, 18, 0),
            "arm_n_sh": (0, 10, 0),   "arm_n_el": (0, -88, 0),
            "arm_f_sh": (0, -14, 0),  "arm_f_el": (0, -72, 0),
            "knife_rot": (0, 12, 0), "coat_ry": 12,
            "scarf_base": -4, "scarf_wave": 6.2, "scarf_amp": 8,
        },
    ]

    render_pose_sequence(scene, p, run_6f, out_raw / "run_6f", "run", show_rifle=True, show_knife=False)
    render_pose_sequence(scene, p, slash_8f, out_raw / "slash_8f", "slash", show_rifle=False, show_knife=True)
    print("BLENDER_PROTO_RENDER_OK")


if __name__ == "__main__":
    main()
