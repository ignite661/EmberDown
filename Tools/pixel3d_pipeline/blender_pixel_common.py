"""
EmberDown Blender 5.2+ 通用 3D -> 硬像素赛璐珞渲染核心（供所有角色与 Mixamo .fbx 动画共用！）：
- 锁死 BLENDER_EEVEE + 1 采样零 TAA 模糊 + filter_size=0.01 零插值模糊 + 透明背景；
- 统一 2.5D 标志性微 3/4 正交相机（面向右，略向镜头偏转 18° 展示立体双肩与武器厚度，同时保留纯正横版清版可读性！）；
- 三色阶暗黑哥特赛璐珞 Shader（暗部压冷紫、亮部提锐利高光，完美杜绝 3D 塑料渐变感！）。
"""

import math
import bpy
from mathutils import Euler, Vector


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 96
    scene.render.resolution_y = 96
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.filter_size = 0.01
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.compression = 15

    # 关键：关闭所有时间与空间抗锯齿，保证 96x96 像素边缘刀切般锋利！
    if hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = 1
    if hasattr(scene.eevee, "use_taa_reprojection"):
        scene.eevee.use_taa_reprojection = False
    if hasattr(scene.eevee, "use_shadows"):
        scene.eevee.use_shadows = False

    # 保证颜色线性还原（不让 Filmic/AgX 把鲜艳的余烬橙和绯红围巾洗灰！）
    for vt in ("Standard", "NONE"):
        try:
            scene.view_settings.view_transform = vt
            break
        except Exception:
            pass
    scene.view_settings.exposure = 0.0
    return scene


def setup_pixel_camera_and_lights(
    scene,
    ortho_scale: float = 2.45,
    target_z: float = 0.96,
    yaw_deg: float = -18.0,
    pitch_deg: float = 8.0,
):
    """
    建立正交 2.5D 像素摄像机（角色面朝 +X 轴向右，相机位于 -Y 侧看过去并微偏 18° 立体角）与高对比硬主光。
    """
    cam_data = bpy.data.cameras.new("PixelCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho_scale
    cam_data.clip_start = 0.1
    cam_data.clip_end = 50.0
    cam_obj = bpy.data.objects.new("PixelCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # 将相机放在距原点 dist 处，面向 (0, 0, target_z)
    dist = 8.0
    yaw = math.radians(yaw_deg)
    pitch = math.radians(pitch_deg)
    cam_x = -dist * math.sin(yaw) * math.cos(pitch)
    cam_y = -dist * math.cos(yaw) * math.cos(pitch)
    cam_z = target_z + dist * math.sin(pitch)
    cam_obj.location = (cam_x, cam_y, cam_z)

    direction = Vector((0.0, 0.0, target_z)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    # 主方向硬光（从前上方 45° 打来，确保正面面甲、胸甲与腿部有极其干净的明暗分界！）
    key_data = bpy.data.lights.new("KeySun", type="SUN")
    key_data.energy = 3.2
    key_obj = bpy.data.objects.new("KeySun", key_data)
    scene.collection.objects.link(key_obj)
    key_obj.rotation_euler = Euler((math.radians(48), math.radians(-22), math.radians(24)), "XYZ")

    # 暖橙血月背侧轮廓补光（让暗部有微弱哥特轮廓分离）
    rim_data = bpy.data.lights.new("RimSun", type="SUN")
    rim_data.energy = 0.8
    rim_obj = bpy.data.objects.new("RimSun", rim_data)
    scene.collection.objects.link(rim_obj)
    rim_obj.rotation_euler = Euler((math.radians(72), math.radians(15), math.radians(-145)), "XYZ")

    return cam_obj


def make_cel_material(
    name: str,
    dark_hex: tuple[float, float, float],
    mid_hex: tuple[float, float, float],
    light_hex: tuple[float, float, float],
    emissive: bool = False,
    emissive_strength: float = 1.6,
):
    """三色阶硬像素赛璐珞材质：Diffuse -> ShaderToRGB -> Constant ColorRamp -> Output（无任何 3D 塑料感！）。"""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out_node = nt.nodes.new("ShaderNodeOutputMaterial")
    out_node.location = (600, 0)

    if emissive:
        emit = nt.nodes.new("ShaderNodeEmission")
        emit.inputs["Color"].default_value = (*light_hex, 1.0)
        emit.inputs["Strength"].default_value = emissive_strength
        nt.links.new(emit.outputs["Emission"], out_node.inputs["Surface"])
        return mat

    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    diff.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    diff.location = (-200, 0)

    s2rgb = nt.nodes.new("ShaderNodeShaderToRGB")
    s2rgb.location = (0, 0)

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.location = (200, 0)
    ramp.color_ramp.interpolation = "CONSTANT"
    # 3 色阶：暗部 [0..0.34] / 中间调 [0.34..0.72] / 高光 [0.72..1.0]
    e0 = ramp.color_ramp.elements[0]
    e0.position = 0.0
    e0.color = (*dark_hex, 1.0)
    e1 = ramp.color_ramp.elements[1]
    e1.position = 0.34
    e1.color = (*mid_hex, 1.0)
    e2 = ramp.color_ramp.elements.new(0.72)
    e2.color = (*light_hex, 1.0)

    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs["Strength"].default_value = 1.0
    emit.location = (420, 0)

    nt.links.new(diff.outputs["BSDF"], s2rgb.inputs["Shader"])
    nt.links.new(s2rgb.outputs["Color"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], emit.inputs["Color"])
    nt.links.new(emit.outputs["Emission"], out_node.inputs["Surface"])
    return mat


def rgb255(r: int, g: int, b: int) -> tuple[float, float, float]:
    # sRGB -> Linear 精确校正，确保导出 PNG 100% 还原暗黑哥特深邃炭黑与炽热猩红！
    def to_lin(c: int) -> float:
        x = c / 255.0
        return x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.2

    return (to_lin(r), to_lin(g), to_lin(b))
