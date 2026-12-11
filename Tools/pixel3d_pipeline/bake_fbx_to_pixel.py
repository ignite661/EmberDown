"""
EmberDown 通用 3D 动作 (.fbx / .glb) -> 96x96 硬像素精灵表一键烘焙器（灰烬 / 剑士 / 未来新角色全通用！）：
用法（任意 Mixamo 免费动捕 .fbx 或已绑骨 .glb 都能直接扔进来！）：
  E:\\ComfyUI_windows_portable\\python_embeded\\python.exe Tools/pixel3d_pipeline/bake_fbx_to_pixel.py ^
      --input path/to/mixamo_run.fbx --name ash_run_6f --frames 6 --fps 12 --facing-rot-z -90

可选参数：
  --frames N          自动在动作帧区间均匀抽取 N 帧（默认 6）
  --pick 1,4,8,12     手工指定精确非匀速黄金帧号（覆盖 --frames，最适合攻击出招+收招！）
  --ortho-scale 2.45  调整角色画面占比（默认 2.45）
  --facing-rot-z -90  将角色朝向统一旋转至 +X 向右（Mixamo 默认面朝 -Y，绕 Z 转 +90° 面向 +X）
  --keep-materials    保留模型原有贴图/材质并转为赛璐珞明暗，不强制覆盖颜色
"""

import argparse
import shutil
import subprocess
import sys
from pathlib import Path
from PIL import Image

THIS_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(THIS_DIR))

from pixel_post import add_pixel_outline, calibrate_sequence_ground, hard_alpha_clean, pack_outputs

BLENDER_EXE = Path(r"D:\soft\blender-5.2.4-windows-x64\blender.exe")
ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_ROOT = ROOT / "Tools" / "raw_cache" / "pixel3d_baked"

BLENDER_WORKER = r"""
import math, sys, json
from pathlib import Path
import bpy
from mathutils import Euler, Vector

sys.path.insert(0, sys.argv[-2])
from blender_pixel_common import reset_scene, setup_pixel_camera_and_lights

cfg = json.loads(sys.argv[-1])
in_path = Path(cfg["input"])
out_raw = Path(cfg["out_raw"])
out_raw.mkdir(parents=True, exist_ok=True)

scene = reset_scene()

# 导入 FBX 或 GLB
ext = in_path.suffix.lower()
if ext == ".fbx":
    bpy.ops.import_scene.fbx(filepath=str(in_path), automatic_bone_orientation=True)
elif ext in (".glb", ".gltf"):
    bpy.ops.import_scene.gltf(filepath=str(in_path))
else:
    raise RuntimeError(f"Unsupported 3D format: {ext}")

# 创建根空物体统一旋转朝向（默认 Mixamo 面向 -Y，绕 Z 轴转 +90° 面向 +X 向右！）与原地归零
imported = [o for o in scene.objects if o.parent is None]
root = bpy.data.objects.new("BakeRoot", None)
scene.collection.objects.link(root)
for o in imported:
    o.parent = root
root.rotation_euler = Euler((0.0, 0.0, math.radians(cfg["facing_rot_z"])), "XYZ")

# 把导入材质转成三色阶硬像素赛璐珞（保留原贴图/基础色，只去掉 3D 塑料渐变！）
def celify_material(mat):
    if not mat or not mat.use_nodes:
        return
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    out_n = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"), None)
    if not bsdf or not out_n:
        return

    base_input = bsdf.inputs["Base Color"]
    color_link = base_input.links[0].from_socket if base_input.is_linked else None
    base_val = tuple(base_input.default_value)

    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    diff.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    s2rgb = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "CONSTANT"
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (0.38, 0.34, 0.48, 1.0) # 冷紫阴影乘色
    ramp.color_ramp.elements[1].position = 0.35
    ramp.color_ramp.elements[1].color = (0.86, 0.85, 0.90, 1.0) # 中间调
    e2 = ramp.color_ramp.elements.new(0.75)
    e2.color = (1.18, 1.15, 1.12, 1.0)                          # 锐利高光

    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    if color_link:
        nt.links.new(color_link, mix.inputs[6])
    else:
        mix.inputs[6].default_value = base_val

    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs["Strength"].default_value = 1.0

    nt.links.new(diff.outputs["BSDF"], s2rgb.inputs["Shader"])
    nt.links.new(s2rgb.outputs["Color"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], mix.inputs[7])
    nt.links.new(mix.outputs[2], emit.inputs["Color"])
    nt.links.new(emit.outputs["Emission"], out_n.inputs["Surface"])

for mat in bpy.data.materials:
    celify_material(mat)

# 自动检测动作帧区间与角色高度，自适应正交镜头缩放（让所有不同大小模型统一铺满 70px 身高！）
f_start, f_end = 1, 24
for act in bpy.data.actions:
    if act.frame_range[1] > act.frame_range[0]:
        f_start = int(round(act.frame_range[0]))
        f_end = int(round(act.frame_range[1]))
        break

scene.frame_set(f_start)
bpy.context.view_layer.update()

min_z, max_z = 1e9, -1e9
cx_sum, cy_sum, v_cnt = 0.0, 0.0, 0
deps = bpy.context.evaluated_depsgraph_get()
for obj in scene.objects:
    if obj.type != "MESH":
        continue
    ev = obj.evaluated_get(deps)
    mesh = ev.to_mesh()
    for v in mesh.vertices:
        w = ev.matrix_world @ v.co
        min_z = min(min_z, w.z)
        max_z = max(max_z, w.z)
        cx_sum += w.x
        cy_sum += w.y
        v_cnt += 1
    ev.to_mesh_clear()

# 找到主骨架与 Hips 根骨骼，支持自动抵消 Mixamo 非 In-Place 的水平位移（完整保留真实上下腾空！）
armature = next((o for o in scene.objects if o.type == "ARMATURE"), None)
hips_bone = None
if armature:
    for b in armature.pose.bones:
        if "hips" in b.name.lower() or "root" in b.name.lower():
            hips_bone = b
            break

def get_hips_world_xy():
    if armature and hips_bone:
        w = armature.matrix_world @ hips_bone.head
        return w.x, w.y
    return 0.0, 0.0

if v_cnt > 0:
    height = max(0.1, max_z - min_z)
    scale_factor = 1.72 / height
    root.scale = (scale_factor, scale_factor, scale_factor)
    bpy.context.view_layer.update()
    base_z = -min_z * scale_factor
    if hips_bone:
        hx, hy = get_hips_world_xy()
        root.location = (-hx, -hy, base_z)
    else:
        root.location = (-(cx_sum / v_cnt) * scale_factor, -(cy_sum / v_cnt) * scale_factor, base_z)

setup_pixel_camera_and_lights(
    scene,
    ortho_scale=cfg["ortho_scale"],
    target_z=0.90,
    yaw_deg=cfg["yaw_deg"],
    pitch_deg=7.0,
)

if cfg["pick"]:
    frame_list = cfg["pick"]
else:
    n = max(1, cfg["frames"])
    if n == 1:
        frame_list = [f_start]
    else:
        span = max(1, f_end - f_start)
        step = span / float(n)
        frame_list = [int(round(f_start + i * step)) for i in range(n)]

base_root_z = root.location.z
for idx, fr in enumerate(frame_list):
    scene.frame_set(fr)
    bpy.context.view_layer.update()
    if cfg["lock_root"] and hips_bone:
        # 每帧将骨盆水平重心回中，保留真实 Z 轴起伏与四肢跨步！
        root.location = (0.0, 0.0, base_root_z)
        bpy.context.view_layer.update()
        hx, hy = get_hips_world_xy()
        root.location = (-hx, -hy, base_root_z)
        bpy.context.view_layer.update()
    scene.render.filepath = str(out_raw / f"f_{idx:02d}.png")
    bpy.ops.render.render(write_still=True)

print("FBX_BAKE_OK", frame_list)
"""


def main():
    parser = argparse.ArgumentParser(description="EmberDown 3D (.fbx/.glb) -> 96x96 Hard-Pixel Sheet Baker")
    parser.add_argument("--input", required=True, help="Path to .fbx or .glb animation file")
    parser.add_argument("--name", required=True, help="Output sprite sheet base name (e.g. ash_run_6f)")
    parser.add_argument("--frames", type=int, default=6, help="Number of frames to sample evenly")
    parser.add_argument("--pick", default="", help="Comma-separated exact frame numbers (e.g. 1,4,7,12,16)")
    parser.add_argument("--fps", type=float, default=12.0, help="Preview GIF playback FPS")
    parser.add_argument("--facing-rot-z", type=float, default=90.0, help="Z rotation deg to face +X right (Mixamo=90)")
    parser.add_argument("--ortho-scale", type=float, default=2.15, help="Ortho camera framing size")
    parser.add_argument("--yaw-deg", type=float, default=-18.0, help="3/4 camera yaw angle")
    parser.add_argument("--no-lock-root", action="store_true", help="Disable auto X/Y root centering")
    args = parser.parse_args()

    in_path = Path(args.input).resolve()
    assert in_path.exists(), f"Input file not found: {in_path}"

    raw_dir = OUT_ROOT / f"_raw_{args.name}"
    if raw_dir.exists():
        shutil.rmtree(raw_dir)
    raw_dir.mkdir(parents=True, exist_ok=True)

    worker_py = raw_dir / "_worker.py"
    worker_py.write_text(BLENDER_WORKER, encoding="utf-8")

    import json

    pick_list = [int(x.strip()) for x in args.pick.split(",") if x.strip()] if args.pick else []
    cfg = {
        "input": str(in_path),
        "out_raw": str(raw_dir),
        "frames": args.frames,
        "pick": pick_list,
        "facing_rot_z": args.facing_rot_z,
        "ortho_scale": args.ortho_scale,
        "yaw_deg": args.yaw_deg,
        "lock_root": not args.no_lock_root,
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
    if res.returncode != 0 or "FBX_BAKE_OK" not in res.stdout:
        print("STDOUT:", res.stdout[-1200:])
        print("STDERR:", res.stderr[-1200:])
        sys.exit(1)

    pngs = sorted(raw_dir.glob("f_*.png"))
    frames = [add_pixel_outline(hard_alpha_clean(Image.open(p))) for p in pngs]
    frames = calibrate_sequence_ground(frames, target_ground_y=90)
    dur_ms = [max(35, int(round(1000.0 / max(1.0, args.fps))))] * len(frames)

    out_dir = OUT_ROOT / args.name
    outputs = pack_outputs(frames, out_dir, args.name, dur_ms, export_aseprite=True)
    print(f"Baked [{args.name}] ({len(frames)} frames):")
    for k, v in outputs.items():
        print(f"  {k}: {v}")


if __name__ == "__main__":
    main()
