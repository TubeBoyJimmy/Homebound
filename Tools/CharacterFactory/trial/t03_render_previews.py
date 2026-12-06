# -*- coding: utf-8 -*-
"""
第 1 步 A 案試作：Blender 預覽圖（穿好衣服的角色；正面、側面、斜前方，距離 1 公尺；每一種臉）。

規則（內容規則 §3.11）：
  - 只開 t01 存的 .blend（已經合併、穿好衣服的角色）。
  - 每一張圖算之前，重新跑一次穿衣檢查（cf_trial_common.coverage_check），而且 .blend 裡的
    hb_coverage_passed 也要是 True；任何一個沒過就丟出例外，不算圖。
  - 鏡頭在眼睛的高度（1.2 公尺以上），水平看過去，不從低角度。

畫法：EEVEE，卡通著色（Diffuse → Shader to RGB → 兩階的 Color Ramp → 乘上貼圖 → Emission），
近似 Unity 的 MToon（亮部色、陰影色兩階）。描邊不畫（和 Unity 端一樣關掉描邊）。

用法：
  blender.exe --background --python-exit-code 1 --python t03_render_previews.py -- --who F|M [--out-dir <資料夾>]
"""

import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_trial_common as T  # noqa: E402
C = T.C

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

# 預設放在工廠的中間產物資料夾（被 gitignore）；2026-12-06 試作的圖在 E:/Dev/hb/passengers-shots/blender
DEFAULT_OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "out", "trial", "shots")


def parse():
    args = C.script_args()
    opts = {"who": "F", "out-dir": DEFAULT_OUT, "res": "1024"}
    i = 0
    while i < len(args):
        k = args[i].lstrip("-")
        if k not in opts:
            raise SystemExit("不認得的參數：%s" % args[i])
        opts[k] = args[i + 1]
        i += 2
    return opts


def toon_material(name, image_path, shade_ratio, closest=False):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = 'CONSTANT'
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (*shade_ratio, 1.0)
    ramp.color_ramp.elements[1].position = 0.42
    ramp.color_ramp.elements[1].color = (1, 1, 1, 1)
    tex = nt.nodes.new("ShaderNodeTexImage")
    img = bpy.data.images.load(image_path, check_existing=True)
    img.reload()
    tex.image = img
    tex.interpolation = 'Closest' if closest else 'Linear'
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = 'RGBA'
    mul.blend_type = 'MULTIPLY'
    mul.inputs["Factor"].default_value = 1.0
    emit = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(diff.outputs["BSDF"], s2r.inputs["Shader"])
    nt.links.new(s2r.outputs["Color"], ramp.inputs["Fac"])
    nt.links.new(tex.outputs["Color"], mul.inputs["A"])
    nt.links.new(ramp.outputs["Color"], mul.inputs["B"])
    nt.links.new(mul.outputs["Result"], emit.inputs["Color"])
    nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])
    return mat


def flat_color_image(name, rgb_srgb):
    import numpy as np
    img = bpy.data.images.get(name) or bpy.data.images.new(name, 4, 4)
    px = np.ones((4, 4, 4), dtype=np.float32)
    px[..., :3] = rgb_srgb
    img.pixels.foreach_set(px.ravel())
    path = os.path.join(T.OUT_TRIAL_DIR, name + ".png")
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return path


def ratio(lit_hex, shade_hex):
    lit, sh = T.hex_rgb(lit_hex), T.hex_rgb(shade_hex)
    return tuple(min(1.0, s / max(l, 1e-3)) for l, s in zip(lit, sh))


def setup_scene(res):
    sc = bpy.context.scene
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    sc.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in engines else 'BLENDER_EEVEE'
    sc.render.resolution_x = res
    sc.render.resolution_y = int(res * 1.25)
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'None'
    world = bpy.data.worlds.get("HB_World") or bpy.data.worlds.new("HB_World")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.52, 0.55, 0.6, 1.0)
    bg.inputs["Strength"].default_value = 0.35
    sc.world = world
    for o in list(bpy.data.objects):
        if o.type in ('LIGHT', 'CAMERA'):
            bpy.data.objects.remove(o, do_unlink=True)
    sun_data = bpy.data.lights.new("HB_Key", 'SUN')
    sun_data.energy = 2.4
    sun = bpy.data.objects.new("HB_Key", sun_data)
    sc.collection.objects.link(sun)
    # 前上方偏左（角色面向 -Y）
    sun.rotation_euler = (math.radians(55), 0.0, math.radians(-25))
    cam_data = bpy.data.cameras.new("HB_Cam")
    cam = bpy.data.objects.new("HB_Cam", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


def look_at(cam, eye, target, fov_deg):
    cam.location = eye
    d = (Vector(target) - Vector(eye)).normalized()
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    cam.data.sensor_fit = 'VERTICAL'  # 先設定，再設定視角（反過來的話第一張圖的視角會不一樣）
    cam.data.angle = math.radians(fov_deg)


def main():
    opts = parse()
    spec = T.SPECS[opts["who"]]
    blend = os.path.join(T.OUT_TRIAL_DIR, spec["id"] + ".blend")
    bpy.ops.wm.open_mainfile(filepath=blend)
    res = int(opts["res"])
    cam = setup_scene(res)
    out_dir = opts["out-dir"]
    os.makedirs(out_dir, exist_ok=True)
    tex_dir = os.path.join(T.UNITY_TRIAL_DIR, "Textures")

    skin_ratio = ratio(spec["skin"]["lit"], spec["skin"]["shade"])
    hair_img = flat_color_image(spec["id"] + "_HairColor", T.hex_rgb(spec["hair_color"]["lit"]))
    hair_mat = toon_material("Prev_Hair", hair_img, ratio(spec["hair_color"]["lit"], spec["hair_color"]["shade"]))
    cloth_mat = toon_material("Prev_Cloth", os.path.join(tex_dir, spec["id"] + "_Palette_v0.png"), (0.62, 0.62, 0.68), closest=True)

    bodies = {}
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.name.startswith(spec["id"] + "_"):
            bodies[o.name.split("_")[-1]] = o
    written = []
    for style, variant in (("F1", "Paint"), ("F2", "Paint"), ("F3", "Eyes")):
        body = bodies[variant]
        root = body.parent
        # 穿衣檢查：.blend 裡的紀錄 + 現在重新檢查（沒過就不算圖）
        if not bool(root.get("hb_coverage_passed")) or not bool(body.get("hb_coverage_passed")):
            raise RuntimeError("穿衣檢查的紀錄不是通過，不算圖：%s" % body.name)
        cov = T.coverage_check(body, [body], root, body_face_filter=lambda p: p.material_index == T.SLOT_SKIN)
        T.require_clothed(cov, body.name)
        for name, o in bodies.items():
            hide = (o != body)
            o.hide_render = hide
            o.hide_viewport = hide
        skin_mat = toon_material("Prev_Skin_" + style, os.path.join(tex_dir, "%s_Face_%s.png" % (spec["id"], style)), skin_ratio)
        body.data.materials[T.SLOT_SKIN] = skin_mat
        body.data.materials[T.SLOT_CLOTH] = cloth_mat
        body.data.materials[T.SLOT_HAIR] = hair_mat
        # 臉的位置（骨架的 head 骨頭；角色面向 -Y）
        head = root.matrix_world @ root.data.bones["head"].head_local
        eye_z = head.z + 0.035
        face_y = -0.13
        target = Vector((0.0, -0.05, eye_z - 0.13))
        views = {
            "front": Vector((0.0, face_y - 1.0, eye_z)),
            "side": Vector((1.0, -0.05, eye_z)),
            "threequarter": Vector((math.sin(math.radians(40)) * 1.0, -0.05 - math.cos(math.radians(40)) * 1.0, eye_z)),
        }
        for vname, eye in views.items():
            assert eye.z >= 1.2, "鏡頭高度要 1.2 公尺以上"
            look_at(cam, eye, target, 36.0)
            path = os.path.join(out_dir, "%s_%s_%s_1m.png" % (spec["id"], style, vname))
            bpy.context.scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            written.append(path)
            print("RENDERED", path)
        if style == "F1":
            # 全身（參考用）：正面 3 公尺
            look_at(cam, Vector((0.0, -3.0, 1.45)), Vector((0.0, 0.0, 0.85)), 36.0)
            path = os.path.join(out_dir, "%s_%s_fullbody_3m.png" % (spec["id"], style))
            bpy.context.scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            written.append(path)
            print("RENDERED", path)
    print("完成", len(written))


main()
