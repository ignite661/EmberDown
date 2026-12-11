"""
EmberDown 终极 3D -> 32-bit 像素角色「一键穿甲烘焙器」（零建模 / 零云端额度 / Mixamo 2500+ 动作全通用！）：
原理：
  1. 导入任意 Mixamo 标准骨架动作 .fbx（保留真人动捕的流畅肌体轮廓与自然力学！）；
  2. 将原白模皮肤改为暗黑哥特修身战术内衬；
  3. 每帧从评估后的 mixamorig:* 骨骼实时精准贴合风格化 5.5 头身装备：
     - 灰烬 (--char ash)：加大哑光士官长头盔 + 发光琥珀护目面甲 + 炭黑哥特兜帽 + 护肩胸甲 +
       双股无缝循环波浪飘动猩红余烬围巾 + 后掠短风衣摆 + 护膝重靴 + 双手虎口精确对齐的 M4A1 / USP-S / M9！
  4. 无头 EEVEE 赛璐珞 3 色阶硬像素渲染 + 自动 Hips 水平回中 + 1px 哥特描边 + .aseprite 工程一键出货！

用法示例：
  E:\\ComfyUI_windows_portable\\python_embeded\\python.exe Tools/pixel3d_pipeline/dress_and_bake.py ^
      --input "C:\\Users\\Administrator\\Downloads\\Rifle Run.fbx" ^
      --char ash --weapon m4a1 --name ash_mocap_run_6f --frames 6 --fps 12
"""

import argparse
import json
import shutil
import subprocess
import sys
from pathlib import Path
from PIL import Image

THIS_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(THIS_DIR))

from pixel_post import (
    add_pixel_outline,
    calibrate_sequence_ground,
    draw_crescent_smear,
    hard_alpha_clean,
    pack_outputs,
)

BLENDER_EXE = Path(r"D:\soft\blender-5.2.4-windows-x64\blender.exe")
ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_ROOT = ROOT / "Tools" / "raw_cache" / "pixel3d_dressed"

BLENDER_WORKER = r"""
import math, sys, json
from pathlib import Path
import bpy
from mathutils import Euler, Matrix, Vector

sys.path.insert(0, sys.argv[-2])
from blender_pixel_common import (
    make_cel_material,
    reset_scene,
    rgb255,
    setup_pixel_camera_and_lights,
)

cfg = json.loads(sys.argv[-1])
in_path = Path(cfg["input"])
out_raw = Path(cfg["out_raw"])
out_raw.mkdir(parents=True, exist_ok=True)

scene = reset_scene()

# 1. 导入 Mixamo FBX
bpy.ops.import_scene.fbx(filepath=str(in_path), automatic_bone_orientation=True)

# 清理 FBX 自带杂物灯光/相机
for obj in list(scene.objects):
    if obj.type in ("CAMERA", "LIGHT"):
        bpy.data.objects.remove(obj, do_unlink=True)

armature = next((o for o in scene.objects if o.type == "ARMATURE"), None)
assert armature is not None, "No armature found in FBX!"

# 挂统一旋转根节点（Mixamo 默认面朝 -Y，绕 Z 转 +90° 面向 +X 向右！）
root = bpy.data.objects.new("BakeRoot", None)
scene.collection.objects.link(root)
for o in list(scene.objects):
    if o != root and o.parent is None:
        o.parent = root
root.rotation_euler = Euler((0.0, 0.0, math.radians(cfg["facing_rot_z"])), "XYZ")

# 2. 创建暗黑哥特 32-bit 赛璐珞材质组（严格匹配灰烬定妆照色板！）
mats = {
    "suit": make_cel_material("AshSuit", rgb255(18, 21, 30), rgb255(33, 39, 54), rgb255(56, 66, 86)),
    "joints": make_cel_material("AshJoints", rgb255(14, 16, 24), rgb255(24, 28, 38), rgb255(40, 46, 62)),
    "armor": make_cel_material("AshArmor", rgb255(28, 32, 44), rgb255(52, 60, 76), rgb255(88, 100, 122)),
    "hood": make_cel_material("AshHood", rgb255(16, 17, 25), rgb255(30, 33, 45), rgb255(52, 58, 74)),
    "helmet": make_cel_material("AshHelmet", rgb255(32, 37, 48), rgb255(60, 68, 84), rgb255(104, 118, 140)),
    "visor": make_cel_material("AshVisor", rgb255(255, 162, 26), rgb255(255, 194, 48), rgb255(255, 228, 92), emissive=True, emissive_strength=1.35),
    "scarf": make_cel_material("AshScarf", rgb255(102, 18, 28), rgb255(172, 32, 40), rgb255(222, 64, 48)),
    "scarf_ember": make_cel_material("AshScarfEmber", rgb255(220, 78, 24), rgb255(248, 142, 36), rgb255(255, 212, 72), emissive=True, emissive_strength=1.22),
    "boot": make_cel_material("AshBoot", rgb255(16, 15, 22), rgb255(32, 31, 44), rgb255(58, 56, 74)),
    "gun": make_cel_material("AshGun", rgb255(20, 22, 28), rgb255(48, 54, 66), rgb255(94, 106, 124)),
    "gun_accent": make_cel_material("AshGunAccent", rgb255(180, 96, 30), rgb255(236, 142, 44), rgb255(255, 194, 72)),
    "blade": make_cel_material("AshBlade", rgb255(145, 162, 184), rgb255(214, 228, 244), rgb255(255, 255, 255), emissive=True, emissive_strength=1.15),
}

# 将 Mixamo 原生人体网格替换成暗黑战术紧身作战服（完美保留真实肌体轮廓与自然关节弯曲！）
for obj in scene.objects:
    if obj.type == "MESH":
        obj.data.materials.clear()
        is_joint = "joint" in obj.name.lower()
        obj.data.materials.append(mats["joints"] if is_joint else mats["suit"])

# 3. 辅助几何体构建器（带圆角倒角，渲染到 96x96 像素极其锐利饱满！）
def new_pivot(name):
    em = bpy.data.objects.new(name, None)
    scene.collection.objects.link(em)
    return em

def add_box(name, size, loc, parent, mat, rot=(0.0, 0.0, 0.0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0.0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
    obj.parent = parent
    obj.location = loc
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    return obj

def add_cyl(name, radius, depth, loc, parent, mat, rot=(0.0, 0.0, 0.0), verts=10):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.parent = parent
    obj.location = loc
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    return obj

def add_sphere(name, scale, loc, parent, mat, segs=12, rings=8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings, radius=0.5, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    obj.parent = parent
    obj.location = loc
    obj.data.materials.append(mat)
    return obj

# ==================== 4. 构造「灰烬 (Ash)」全套风格化 5.5 头身暗黑战术装具 ====================
gear = {}

# 4.1 士官长战术头盔 + 宽幅发光琥珀面甲 + 尖顶弧面哥特兜帽（5.5 头身二次元暗黑英雄比例！）
head_gear = new_pivot("Gear_Head")
add_sphere("HelmetDome", (0.31, 0.28, 0.31), (0.01, 0.0, 0.13), head_gear, mats["helmet"])
add_box("HelmetChin", (0.25, 0.22, 0.12), (0.06, 0.0, 0.04), head_gear, mats["armor"], bevel=0.03)
add_box("HelmetVisor", (0.15, 0.24, 0.095), (0.12, 0.0, 0.14), head_gear, mats["visor"], rot=(0, 0.08, 0), bevel=0.02)
add_box("HelmetBrim", (0.24, 0.28, 0.055), (0.06, 0.0, 0.22), head_gear, mats["helmet"], rot=(0, 0.14, 0), bevel=0.015)
# 流线尖顶哥特兜帽（圆润弧顶 + 脑后尖角垂坠，绝不平头方块！）
add_sphere("HoodArc", (0.37, 0.35, 0.33), (-0.03, 0.0, 0.17), head_gear, mats["hood"])
add_box("HoodPeak", (0.24, 0.26, 0.16), (-0.16, 0.0, 0.23), head_gear, mats["hood"], rot=(0, 0.42, 0), bevel=0.045)
add_box("HoodDrape", (0.18, 0.33, 0.26), (-0.14, 0.0, 0.06), head_gear, mats["hood"], rot=(0, 0.22, 0), bevel=0.04)
gear["head"] = head_gear

# 4.2 胸甲 + 猩红厚领围 + 战术腰带
chest_gear = new_pivot("Gear_Chest")
add_box("ChestArmor", (0.28, 0.35, 0.32), (0.02, 0.0, 0.05), chest_gear, mats["armor"], bevel=0.04)
add_box("ChestCore", (0.31, 0.24, 0.16), (0.04, 0.0, 0.11), chest_gear, mats["helmet"], bevel=0.025)
add_cyl("ScarfCollar", 0.19, 0.11, (0.0, 0.0, 0.22), chest_gear, mats["scarf"], verts=12)
gear["chest"] = chest_gear

belt_gear = new_pivot("Gear_Belt")
add_box("BeltMain", (0.25, 0.32, 0.10), (0.0, 0.0, 0.02), belt_gear, mats["boot"], bevel=0.02)
add_box("BeltBuckle", (0.07, 0.10, 0.08), (0.12, 0.0, 0.02), belt_gear, mats["helmet"], bevel=0.01)
# 流线渐收两节飘逸风衣摆（告别僵硬方板！）
coat_tail = new_pivot("Gear_CoatTail")
coat_tail.parent = belt_gear
coat_tail.location = (-0.09, 0.0, -0.02)
add_box("CoatUpper", (0.14, 0.26, 0.24), (-0.05, 0.0, -0.11), coat_tail, mats["hood"], rot=(0.0, 0.32, 0), bevel=0.03)
coat_tip = new_pivot("Gear_CoatTip")
coat_tip.parent = coat_tail
coat_tip.location = (-0.12, 0.0, -0.21)
add_box("CoatLowerR", (0.10, 0.11, 0.22), (-0.04, -0.07, -0.10), coat_tip, mats["hood"], rot=(0.08, 0.48, 0), bevel=0.025)
add_box("CoatLowerL", (0.10, 0.11, 0.22), (-0.04, 0.07, -0.10), coat_tip, mats["hood"], rot=(-0.08, 0.44, 0), bevel=0.025)
gear["belt"] = belt_gear
gear["coat_tail"] = coat_tail
gear["coat_tip"] = coat_tip

# 4.3 双股 5 节波浪飘动猩红余烬长围巾（无缝循环行波 + 燃烧余烬发光尖端！）
scarf_root = new_pivot("Gear_ScarfRoot")
gear["scarf_root"] = scarf_root
gear["scarf_strands"] = []
for s_idx, (y_off, z_off, scale_l) in enumerate([(-0.05, 0.02, 1.0), (0.06, -0.03, 0.84)]):
    strand = []
    parent_p = scarf_root
    seg_lens = [0.22 * scale_l, 0.22 * scale_l, 0.21 * scale_l, 0.19 * scale_l, 0.17 * scale_l]
    for i, slen in enumerate(seg_lens):
        sp = new_pivot(f"Scarf_{s_idx}_{i}")
        sp.parent = parent_p
        sp.location = (-0.12, y_off, z_off) if i == 0 else (-seg_lens[i - 1] * 0.90, 0.0, 0.0)
        w = (0.14 - i * 0.014) * scale_l
        th = (0.075 - i * 0.008)
        mat = mats["scarf_ember"] if i >= 3 else mats["scarf"]
        add_box(f"ScarfSeg_{s_idx}_{i}", (slen, w, th), (-slen * 0.5, 0.0, 0.0), sp, mat, bevel=0.012)
        strand.append(sp)
        parent_p = sp
    gear["scarf_strands"].append(strand)

# 4.4 双肩重型战术护肩 + 护膝 + 厚底军靴
for side in ("L", "R"):
    sh = new_pivot(f"Gear_Shoulder_{side}")
    add_sphere(f"Pauldron_{side}", (0.22, 0.22, 0.20), (0.0, 0.0, 0.02), sh, mats["helmet"])
    gear[f"shoulder_{side}"] = sh

    kn = new_pivot(f"Gear_Knee_{side}")
    add_box(f"KneePad_{side}", (0.14, 0.14, 0.13), (0.05, 0.0, 0.0), kn, mats["helmet"], bevel=0.025)
    gear[f"knee_{side}"] = kn

    bt = new_pivot(f"Gear_Boot_{side}")
    add_box(f"BootShaft_{side}", (0.17, 0.15, 0.20), (-0.01, 0.0, 0.08), bt, mats["boot"], bevel=0.025)
    add_box(f"BootSole_{side}", (0.29, 0.16, 0.11), (0.06, 0.0, 0.01), bt, mats["boot"], bevel=0.02)
    gear[f"boot_{side}"] = bt

# 4.5 手持武器（M4A1 突击步枪 / USP-S / M9 匕首）
weapon_mode = cfg["weapon"]
weapon_pivot = new_pivot("Gear_Weapon")
if weapon_mode == "m4a1":
    # 沿本地 +X 轴朝前（枪托在负 X，枪口在正 X）
    add_box("M4_Receiver", (0.44, 0.08, 0.12), (0.14, 0.0, 0.04), weapon_pivot, mats["gun"], bevel=0.012)
    add_box("M4_Handguard", (0.28, 0.075, 0.095), (0.44, 0.0, 0.05), weapon_pivot, mats["armor"], bevel=0.01)
    add_cyl("M4_Barrel", 0.024, 0.28, (0.68, 0.0, 0.055), weapon_pivot, mats["helmet"], rot=(0, math.pi * 0.5, 0), verts=8)
    add_box("M4_Stock", (0.26, 0.07, 0.12), (-0.18, 0.0, 0.03), weapon_pivot, mats["boot"], bevel=0.012)
    add_box("M4_Mag", (0.085, 0.06, 0.21), (0.22, 0.0, -0.10), weapon_pivot, mats["boot"], rot=(0, -0.22, 0), bevel=0.01)
    add_box("M4_Optic", (0.14, 0.06, 0.06), (0.14, 0.0, 0.12), weapon_pivot, mats["helmet"], bevel=0.008)
    add_box("M4_EmberRail", (0.18, 0.085, 0.028), (0.42, 0.0, 0.06), weapon_pivot, mats["gun_accent"], bevel=0.004)
elif weapon_mode == "pistol":
    add_box("USP_Slide", (0.28, 0.06, 0.085), (0.12, 0.0, 0.05), weapon_pivot, mats["gun"], bevel=0.01)
    add_cyl("USP_Silencer", 0.026, 0.20, (0.34, 0.0, 0.055), weapon_pivot, mats["boot"], rot=(0, math.pi * 0.5, 0), verts=8)
    add_box("USP_Grip", (0.08, 0.055, 0.13), (0.01, 0.0, -0.04), weapon_pivot, mats["boot"], rot=(0, 0.20, 0), bevel=0.01)
elif weapon_mode == "knife":
    add_box("M9_Handle", (0.14, 0.05, 0.055), (0.0, 0.0, 0.0), weapon_pivot, mats["boot"], bevel=0.008)
    add_box("M9_Guard", (0.04, 0.08, 0.12), (0.08, 0.0, 0.0), weapon_pivot, mats["helmet"], bevel=0.005)
    add_box("M9_Blade", (0.38, 0.04, 0.09), (0.28, 0.0, 0.01), weapon_pivot, mats["blade"], bevel=0.006)
gear["weapon"] = weapon_pivot

# ==================== 5. 动作帧区间检测、高度归一化与骨骼查找 ====================
def find_bone(suffix):
    for b in armature.pose.bones:
        if b.name.lower().endswith(suffix.lower()):
            return b
    return None

b_hips = find_bone("Hips")
b_spine = find_bone("Spine")
b_spine2 = find_bone("Spine2") or find_bone("Spine1")
b_neck = find_bone("Neck") or b_spine2
b_head = find_bone("Head")
b_l_arm = find_bone("LeftArm")
b_r_arm = find_bone("RightArm")
b_l_hand = find_bone("LeftHand")
b_r_hand = find_bone("RightHand")
b_l_leg = find_bone("LeftLeg")
b_r_leg = find_bone("RightLeg")
b_l_foot = find_bone("LeftFoot")
b_r_foot = find_bone("RightFoot")

def bone_world_head(b):
    return armature.matrix_world @ b.head

def bone_world_tail(b):
    return armature.matrix_world @ b.tail

f_start, f_end = 1, 24
for act in bpy.data.actions:
    if act.frame_range[1] > act.frame_range[0]:
        f_start = int(round(act.frame_range[0]))
        f_end = int(round(act.frame_range[1]))
        break

scene.frame_set(f_start)
bpy.context.view_layer.update()

# 归一化人体高度至 1.66（加上风格化头盔兜帽后总高约 1.76，在 96x96 画布占完美 70px 身高！）
min_z, max_z = 1e9, -1e9
deps = bpy.context.evaluated_depsgraph_get()
for obj in scene.objects:
    if obj.type == "MESH" and obj.parent == armature:
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        for v in mesh.vertices:
            wz = (ev.matrix_world @ v.co).z
            min_z = min(min_z, wz)
            max_z = max(max_z, wz)
        ev.to_mesh_clear()

height = max(0.1, max_z - min_z)
scale_factor = 1.64 / height
root.scale = (scale_factor, scale_factor, scale_factor)
bpy.context.view_layer.update()
base_root_z = -min_z * scale_factor

setup_pixel_camera_and_lights(
    scene,
    ortho_scale=cfg["ortho_scale"],
    target_z=0.92,
    yaw_deg=cfg["yaw_deg"],
    pitch_deg=7.0,
)

if cfg["pick"]:
    frame_list = cfg["pick"]
else:
    n = max(1, cfg["frames"])
    span = max(1, f_end - f_start)
    step = span / float(n)
    frame_list = [int(round(f_start + i * step)) for i in range(n)]

def sync_gear_to_skeleton(frame_idx, total_frames):
    # 每帧把全套风格化灰烬装具精准贴合到评估后的真实动捕骨骼坐标！
    # 躯干前倾角（由 Hips -> Spine2 向量实时推导！）
    p_hips = bone_world_head(b_hips)
    p_sp2 = bone_world_head(b_spine2)
    torso_vec = (p_sp2 - p_hips).normalized()
    torso_pitch = math.atan2(torso_vec.x, max(0.05, torso_vec.z))

    # 1. 头盔 + 发光面甲 + 兜帽（轻微前倾保持视线水平盯紧前方敌人！）
    p_head = bone_world_head(b_head)
    p_head_t = bone_world_tail(b_head)
    h_vec = (p_head_t - p_head).normalized()
    head_pitch = math.atan2(h_vec.x, max(0.05, h_vec.z)) * 0.45
    gear["head"].location = p_head + Vector((0.0, 0.0, -0.02))
    gear["head"].rotation_euler = Euler((0.0, head_pitch, 0.0), "XYZ")

    # 2. 胸甲与领围
    gear["chest"].location = p_sp2 + Vector((0.0, 0.0, 0.02))
    gear["chest"].rotation_euler = Euler((0.0, torso_pitch * 0.9, 0.0), "XYZ")

    # 3. 腰带与动态后掠风衣摆
    gear["belt"].location = p_hips + Vector((0.0, 0.0, 0.02))
    gear["belt"].rotation_euler = Euler((0.0, torso_pitch * 0.55, 0.0), "XYZ")
    phase = (frame_idx / float(max(1, total_frames))) * math.tau
    gear["coat_tail"].rotation_euler = Euler((0.0, math.radians(10.0 + math.sin(phase * 2.0) * 7.0), 0.0), "XYZ")
    gear["coat_tip"].rotation_euler = Euler((0.0, math.radians(12.0 + math.sin(phase * 2.0 - 0.9) * 11.0), 0.0), "XYZ")

    # 4. 双股无缝循环波浪飘动猩红余烬长围巾！
    p_neck = bone_world_head(b_neck)
    gear["scarf_root"].location = p_neck + Vector((-0.02, 0.0, 0.03))
    for s_idx, strand in enumerate(gear["scarf_strands"]):
        base_lift = -10.0 if s_idx == 0 else 4.0
        for i, sp in enumerate(strand):
            ang = (base_lift if i == 0 else 0.0) + math.sin(phase - i * 0.95 + s_idx * 1.1) * 15.0
            sp.rotation_euler = Euler((0.0, math.radians(ang), 0.0), "XYZ")

    # 5. 双肩护肩 / 护膝 / 战靴
    gear["shoulder_L"].location = bone_world_head(b_l_arm)
    gear["shoulder_R"].location = bone_world_head(b_r_arm)
    gear["knee_L"].location = bone_world_head(b_l_leg)
    gear["knee_R"].location = bone_world_head(b_r_leg)

    for side, bf in (("L", b_l_foot), ("R", b_r_foot)):
        pf = bone_world_head(bf)
        pt = bone_world_tail(bf)
        gear[f"boot_{side}"].location = Vector((pf.x, pf.y, max(0.055, pf.z - 0.05)))
        fdir = pt - pf
        fpitch = math.atan2(-fdir.z, max(0.04, abs(fdir.x))) * 0.45
        gear[f"boot_{side}"].rotation_euler = Euler((0.0, fpitch, 0.0), "XYZ")

    # 6. 双手精确对齐步枪（右手握把 -> 指向左手护木！）
    if weapon_mode != "none":
        p_rh = bone_world_head(b_r_hand)
        p_lh = bone_world_head(b_l_hand)
        gear["weapon"].location = p_rh + Vector((0.0, -0.02, 0.0))
        if weapon_mode == "m4a1":
            aim = p_lh - p_rh
            # 与前向水平略微融合，确保侧面像素剪影中枪身凌厉干脆不歪斜！
            aim_blend = Vector((max(0.28, aim.x), aim.y * 0.45, aim.z * 0.55)).normalized()
            gear["weapon"].rotation_euler = aim_blend.to_track_quat("X", "Z").to_euler()
        else:
            gear["weapon"].rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")

# ==================== 6. 逐帧锁定 Hips 居中并烘焙硬像素帧 ====================
for idx, fr in enumerate(frame_list):
    scene.frame_set(fr)
    bpy.context.view_layer.update()

    # 抵消水平根位移，保留真实 Z 轴腾空与步幅！
    root.location = (0.0, 0.0, base_root_z)
    bpy.context.view_layer.update()
    p_h = bone_world_head(b_hips)
    root.location = (-p_h.x, -p_h.y, base_root_z)
    bpy.context.view_layer.update()

    sync_gear_to_skeleton(idx, len(frame_list))
    bpy.context.view_layer.update()

    scene.render.filepath = str(out_raw / f"f_{idx:02d}.png")
    bpy.ops.render.render(write_still=True)

print("DRESS_BAKE_OK", frame_list)
"""


def main():
    parser = argparse.ArgumentParser(description="EmberDown Mixamo Bone-Dressed Character Pixel Baker")
    parser.add_argument("--input", required=True, help="Mixamo .fbx animation path")
    parser.add_argument("--char", default="ash", choices=["ash"], help="Character costume preset")
    parser.add_argument("--weapon", default="m4a1", choices=["m4a1", "pistol", "knife", "none"])
    parser.add_argument("--name", required=True, help="Output base name")
    parser.add_argument("--frames", type=int, default=6)
    parser.add_argument("--pick", default="")
    parser.add_argument("--fps", type=float, default=12.0)
    parser.add_argument("--facing-rot-z", type=float, default=90.0)
    parser.add_argument("--ortho-scale", type=float, default=2.45)
    parser.add_argument("--yaw-deg", type=float, default=-18.0)
    args = parser.parse_args()

    in_path = Path(args.input).resolve()
    assert in_path.exists(), f"Input not found: {in_path}"

    raw_dir = OUT_ROOT / f"_raw_{args.name}"
    if raw_dir.exists():
        shutil.rmtree(raw_dir)
    raw_dir.mkdir(parents=True, exist_ok=True)

    worker_py = raw_dir / "_worker.py"
    worker_py.write_text(BLENDER_WORKER, encoding="utf-8")

    pick_list = [int(x.strip()) for x in args.pick.split(",") if x.strip()] if args.pick else []
    cfg = {
        "input": str(in_path),
        "out_raw": str(raw_dir),
        "char": args.char,
        "weapon": args.weapon,
        "frames": args.frames,
        "pick": pick_list,
        "facing_rot_z": args.facing_rot_z,
        "ortho_scale": args.ortho_scale,
        "yaw_deg": args.yaw_deg,
    }

    res = subprocess.run(
        [
            str(BLENDER_EXE),
            "--background",
            "--factory-startup",
            "--python",
            str(worker_py),
            "--",
            str(THIS_DIR),
            json.dumps(cfg),
        ],
        capture_output=True,
        text=True,
    )
    if res.returncode != 0 or "DRESS_BAKE_OK" not in res.stdout:
        print("STDOUT:", res.stdout[-1500:])
        print("STDERR:", res.stderr[-1500:])
        sys.exit(1)

    pngs = sorted(raw_dir.glob("f_*.png"))
    frames = [add_pixel_outline(hard_alpha_clean(Image.open(p))) for p in pngs]
    frames = calibrate_sequence_ground(frames, target_ground_y=90)
    dur_ms = [max(35, int(round(1000.0 / max(1.0, args.fps))))] * len(frames)

    out_dir = OUT_ROOT / args.name
    outputs = pack_outputs(frames, out_dir, args.name, dur_ms, export_aseprite=True)
    print(f"Dressed & Baked [{args.name}] ({len(frames)} frames):")
    for k, v in outputs.items():
        print(f"  {k}: {v}")


if __name__ == "__main__":
    main()
