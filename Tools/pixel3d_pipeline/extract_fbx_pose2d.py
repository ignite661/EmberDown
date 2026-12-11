"""
从 Mixamo FBX（如 Rifle Run.fbx）提取精确的 2D 侧视正交骨骼轨迹与关节角度（JSON），
用于驱动 96x96 2D 像素原画分件动画（100% 真实人体步幅/前倾/蹬地生物力学，0 猜测！）。

运行方式（由 Blender 5.2.4 无头执行）：
  blender --background --factory-startup --python extract_fbx_pose2d.py -- ^
      --fbx "C:/Users/Administrator/Downloads/Rifle Run.fbx" ^
      --out "d:/Godot/GodotProject/EmberDown/Tools/raw_cache/mixamo_rifle_run_pose2d.json" ^
      --frames 8
"""

import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

# Blender 命令行 "--" 之后的参数解析
argv = sys.argv
args = argv[argv.index("--") + 1:] if "--" in argv else []
params = {}
i = 0
while i < len(args):
    if args[i].startswith("--") and i + 1 < len(args):
        params[args[i][2:]] = args[i + 1]
        i += 2
    else:
        i += 1

FBX_PATH = params.get("fbx", r"C:\Users\Administrator\Downloads\Rifle Run.fbx")
OUT_PATH = Path(params.get("out", r"d:\Godot\GodotProject\EmberDown\Tools\raw_cache\mixamo_rifle_run_pose2d.json"))
NUM_FRAMES = int(params.get("frames", "8"))
TARGET_HEIGHT_PX = float(params.get("height_px", "72.0"))
GROUND_Y = float(params.get("ground_y", "90.0"))
CENTER_X = float(params.get("center_x", "48.0"))


def find_bone(arm_obj, suffix: str):
    for pb in arm_obj.pose.bones:
        if pb.name == suffix or pb.name.endswith(":" + suffix):
            return pb
    return None


def main():
    # 清空默认场景
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX_PATH)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        raise RuntimeError(f"No armature found in {FBX_PATH}")

    # 获取动画帧范围
    f_start, f_end = 1, 20
    if arm.animation_data and arm.animation_data.action:
        r0, r1 = arm.animation_data.action.frame_range
        f_start = int(round(r0))
        f_end = int(round(r1))

    # Mixamo 循环动画通常首尾帧相同，排除最后一帧防止重复停顿
    span = max(1, f_end - f_start)
    sample_frames = [f_start + span * (k / NUM_FRAMES) for k in range(NUM_FRAMES)]

    bone_names = [
        "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head", "HeadTop_End",
        "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase",
        "RightUpLeg", "RightLeg", "RightFoot", "RightToeBase",
        "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand",
        "RightShoulder", "RightArm", "RightForeArm", "RightHand",
    ]

    scene = bpy.context.scene
    depsgraph = bpy.context.evaluated_depsgraph_get()

    # 先扫一遍全周期，确定角色前进方向（+X 或 +Y 或 -Y）和整体身高/脚底基准
    raw_samples = []
    min_z_all = 1e9
    max_z_all = -1e9
    hips_xy_list = []

    for sf in sample_frames:
        fi = int(math.floor(sf))
        sub = sf - fi
        scene.frame_set(fi, subframe=sub)
        depsgraph.update()

        mat = arm.matrix_world
        pts = {}
        for bn in bone_names:
            pb = find_bone(arm, bn)
            if pb is not None:
                p = mat @ pb.head
                pts[bn] = (float(p.x), float(p.y), float(p.z))
                if bn in ("LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase"):
                    min_z_all = min(min_z_all, float(p.z))
                if bn in ("Head", "HeadTop_End"):
                    max_z_all = max(max_z_all, float(p.z))
                if bn == "Head":
                    # 加上头顶余量（Mixamo Head bone 在耳部附近）
                    tail_p = mat @ pb.tail
                    pts["HeadTop"] = (float(tail_p.x), float(tail_p.y), float(tail_p.z))
                    max_z_all = max(max_z_all, float(tail_p.z))

        hips_xy_list.append(pts["Hips"][:2])
        raw_samples.append((sf, pts))

    # 判断人物面朝方向：从首帧 Head - Hips 或 Toe - Foot 决定侧视投影的前向水平轴！
    p0 = raw_samples[0][1]
    fwd_vec = Vector((
        (p0["LeftToeBase"][0] - p0["LeftFoot"][0]) + (p0["RightToeBase"][0] - p0["RightFoot"][0]),
        (p0["LeftToeBase"][1] - p0["LeftFoot"][1]) + (p0["RightToeBase"][1] - p0["RightFoot"][1]),
        0.0,
    ))
    if fwd_vec.length < 1e-4:
        fwd_vec = Vector((0.0, -1.0, 0.0))
    fwd_vec.normalize()
    # 右手系：depth_vec = up x fwd (指向镜头外/侧方)
    up_vec = Vector((0.0, 0.0, 1.0))
    side_vec = up_vec.cross(fwd_vec).normalized()

    # 如果动画有根位移，计算每帧相对中心轴的平滑漂移并去除，只保留自然周期前后微摆
    # 更简单稳妥：直接以每帧 Hips 的平均前向投影为中心，或直接把每帧 Hips 前向置中
    # （在 2D 横版精灵里，原地居中画布最不抖，但保留 Hips 相对平均步态的轻微前后摇摆更好！）
    hip_fwd_vals = [Vector((xy[0], xy[1], 0.0)).dot(fwd_vec) for xy in hips_xy_list]
    # 线性趋势（如果是前进动画）扣除
    if len(hip_fwd_vals) >= 2:
        slope = (hip_fwd_vals[-1] - hip_fwd_vals[0]) / max(1, len(hip_fwd_vals) - 1)
    else:
        slope = 0.0
    detrended = [hip_fwd_vals[k] - slope * k for k in range(len(hip_fwd_vals))]
    mean_detrend = sum(detrended) / len(detrended)

    # 人物在奔跑中的平均身高映射到 TARGET_HEIGHT_PX（注意：奔跑时比立正矮约 6%，所以用 69px 匹配 74px 立正角色！）
    height_3d = max(1e-4, max_z_all - min_z_all)
    px_per_unit = TARGET_HEIGHT_PX / height_3d

    # 导出逐帧 2D 画布坐标 + 2D 骨骼段角度（相对垂直向下 +Y 的前摆角，正值=向右/前，负值=向左/后）
    def seg_angle_down(a, b):
        dx = b[0] - a[0]
        dy = b[1] - a[1]
        return math.degrees(math.atan2(dx, dy))

    def seg_angle_up(a, b):
        # 躯干前倾角：从 hip 到 neck，相对垂直向上(-Y)顺时针(向右/前倾)为正！
        dx = b[0] - a[0]
        dy = a[1] - b[1]
        return math.degrees(math.atan2(dx, dy))

    out_frames = []
    for k, (sf, pts) in enumerate(raw_samples):
        # 这一帧的世界基准前向原点（去掉匀速前进位移，保留真实周期前冲微动）
        base_fwd = mean_detrend + slope * k
        # 更强稳地限制水平居中：让每帧 Hips 围绕 CENTER_X 轻微自然晃动
        p2d = {}
        depth_info = {}
        for bn, (x, y, z) in pts.items():
            v = Vector((x, y, 0.0))
            f_coord = v.dot(fwd_vec) - base_fwd
            s_coord = v.dot(side_vec)
            px = CENTER_X + f_coord * px_per_unit
            py = GROUND_Y - (z - min_z_all) * px_per_unit
            p2d[bn] = [round(px, 2), round(py, 2)]
            depth_info[bn] = round(s_coord * px_per_unit, 2)

        # 计算精确关节角度
        l_thigh = seg_angle_down(p2d["LeftUpLeg"], p2d["LeftLeg"])
        l_shin = seg_angle_down(p2d["LeftLeg"], p2d["LeftFoot"])
        l_knee_bend = l_thigh - l_shin

        r_thigh = seg_angle_down(p2d["RightUpLeg"], p2d["RightLeg"])
        r_shin = seg_angle_down(p2d["RightLeg"], p2d["RightFoot"])
        r_knee_bend = r_thigh - r_shin

        torso_lean = seg_angle_up(p2d["Hips"], p2d["Neck"])
        head_tilt = seg_angle_up(p2d["Neck"], p2d.get("HeadTop", p2d["Head"]))

        # 判断哪条腿更靠近镜头（side_vec 坐标更大的那条为近景前腿）
        front_side = "Right" if depth_info["RightUpLeg"] >= depth_info["LeftUpLeg"] else "Left"

        out_frames.append({
            "index": k,
            "src_frame": round(sf, 2),
            "front_side": front_side,
            "torso_lean_deg": round(torso_lean, 2),
            "head_tilt_deg": round(head_tilt, 2),
            "left_leg": {
                "thigh_deg": round(l_thigh, 2),
                "shin_deg": round(l_shin, 2),
                "knee_bend_deg": round(l_knee_bend, 2),
            },
            "right_leg": {
                "thigh_deg": round(r_thigh, 2),
                "shin_deg": round(r_shin, 2),
                "knee_bend_deg": round(r_knee_bend, 2),
            },
            "joints_2d": p2d,
            "depth_px": depth_info,
        })

    result = {
        "source_fbx": FBX_PATH,
        "frame_range": [f_start, f_end],
        "num_frames": NUM_FRAMES,
        "height_3d": round(height_3d, 4),
        "px_per_unit": round(px_per_unit, 4),
        "ground_y": GROUND_Y,
        "frames": out_frames,
    }
    OUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    OUT_PATH.write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(f"[OK] Extracted {NUM_FRAMES} mocap 2D frames -> {OUT_PATH}")
    for fr in out_frames:
        j = fr["joints_2d"]
        stride = abs(j["LeftFoot"][0] - j["RightFoot"][0])
        print(
            f"  F{fr['index']}: hip={j['Hips']} neck={j['Neck']} lean={fr['torso_lean_deg']:+.1f}° "
            f"L=({fr['left_leg']['thigh_deg']:+.1f},{fr['left_leg']['knee_bend_deg']:+.1f}) "
            f"R=({fr['right_leg']['thigh_deg']:+.1f},{fr['right_leg']['knee_bend_deg']:+.1f}) "
            f"stride={stride:.1f}px"
        )


if __name__ == "__main__":
    main()
