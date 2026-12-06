# -*- coding: utf-8 -*-
"""
第 1 步 A 案試作：用 MPFB 建一個成年乘客，處理成遊戲用的單一蒙皮網格（3 個材質），輸出 FBX、臉的貼圖、色票、紀錄。

流程（每個步驟的理由見 cf_trial_common.py 與報告）：
  1. 二分法找 height 滑桿，讓赤腳身高等於規格（女 1.63 m、男 1.74 m）。
  2. MPFB 建人：年齡經過成年護欄（女 28 歲、男 45 歲）、game_engine 骨架、低面數拓樸、CC0 衣服與鞋子、CC0 頭髮、
     低面數眼球（F3 才用）。每一項素材先確認是 CC0。
  3. 兩個變體：Paint（F1、F2：補起眼睛的開口，五官畫在臉的貼圖上）、Eyes（F3：保留開口，放 MPFB 的眼球）。
     每個變體：複製角色 → 套用衣服的刪除遮罩（被衣服蓋住的身體三角形刪掉）→ 西裝依貼圖顏色分區（西裝／襯衫／領帶／內裡）
     → 照規格拿掉部件（女：領帶）→ 減面 → 衣服的 UV 對到色票格 → 頭髮加厚、體素重建成不透明髮塊、減面、掛在頭的骨頭
     → 嘴的開口補起來 → 臉的平面 UV → 合併成一個網格（材質槽 0 皮膚／臉、1 衣服、2 頭髮）
     → 只留骨頭群組，權重 clean → limit_total(4) → normalize_all → 穿衣檢查 → 存 .blend（算圖用）
     → 轉 180 度（Unity 裡面向 +Z，見報告的軸向測試）→ 輸出 FBX。
  4. 貼圖：臉 F1（動漫風）、F2（極簡）、F3（只有眼球的虹膜和淡淡的眉毛）、衣服的色票。
  5. 紀錄：<id>.build.json（數字）、<id>.provenance.json（來源）。

用法：
  blender.exe --background --python-exit-code 1 --python t01_build_character.py -- --who F|M [--skip-height]
內容規則：不算圖；穿衣檢查沒過就停（不存算圖用的 .blend）。
"""

import json
import math
import os
import sys
import time

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_trial_common as T  # noqa: E402
import t02_textures as TX  # noqa: E402
C = T.C

import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Vector, Matrix  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

FBX_KWARGS = dict(
    use_selection=True,
    object_types={'ARMATURE', 'MESH'},
    apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y',
    bake_space_transform=True,
    use_mesh_modifiers=True,
    mesh_smooth_type='FACE',
    use_triangles=True,
    use_tspace=False,
    add_leaf_bones=False,
    primary_bone_axis='Y', secondary_bone_axis='X',
    use_armature_deform_only=True,
    bake_anim=False,
    path_mode='STRIP',
    embed_textures=False,
)


def parse():
    args = C.script_args()
    opts = {"who": "F", "skip-height": None}
    i = 0
    while i < len(args):
        k = args[i].lstrip("-")
        if k == "skip-height":
            opts[k] = float(args[i + 1])
            i += 2
            continue
        if k not in opts:
            raise SystemExit("不認得的參數：%s" % args[i])
        opts[k] = args[i + 1]
        i += 2
    return opts


# ---------------------------------------------------------------------------
# 臉的位置（從低面數拓樸的開口和頂點量）
# ---------------------------------------------------------------------------
def face_landmarks(proxy, rig):
    co = [proxy.matrix_world @ v.co for v in proxy.data.vertices]
    loops = T.boundary_loops(proxy)
    info = []
    for vs in loops:
        pts = [co[i] for i in vs]
        c = sum(pts, Vector()) / len(pts)
        info.append({"verts": sorted(vs), "center": c, "n": len(vs),
                     "xmin": min(p.x for p in pts), "xmax": max(p.x for p in pts),
                     "zmin": min(p.z for p in pts), "zmax": max(p.z for p in pts)})
    neck_z = T.bone_world_head(rig, "neck_01").z
    head_loops = [l for l in info if l["center"].z > neck_z]
    eyes = sorted([l for l in head_loops if abs(l["center"].x) > 0.012], key=lambda l: l["center"].x)
    mids = sorted([l for l in head_loops if abs(l["center"].x) <= 0.012], key=lambda l: l["center"].y)
    if len(eyes) != 2 or not mids:
        raise RuntimeError("找不到眼睛和嘴的開口：%s" % [(l["n"], tuple(round(x, 3) for x in l["center"])) for l in head_loops])
    mouth = mids[0]
    eye_z = (eyes[0]["center"].z + eyes[1]["center"].z) / 2
    mouth_z = mouth["center"].z
    front_y = mouth["center"].y
    chin_cands = [p for p in co if abs(p.x) < 0.015 and p.y < front_y + 0.035 and neck_z < p.z < mouth_z]
    chin = min(chin_cands, key=lambda p: p.z)
    nose_cands = [p for p in co if abs(p.x) < 0.01 and mouth_z < p.z < eye_z]
    nose = min(nose_cands, key=lambda p: p.y)
    top = max(co, key=lambda p: p.z)
    return {
        "eye_r": [round(x, 5) for x in eyes[0]["center"]],   # 角色的右眼（x 為負）
        "eye_l": [round(x, 5) for x in eyes[1]["center"]],
        "eye_hole_half_width": round((eyes[1]["xmax"] - eyes[1]["xmin"]) / 2, 5),
        "eye_hole_half_height": round((eyes[1]["zmax"] - eyes[1]["zmin"]) / 2, 5),
        "mouth": [round(x, 5) for x in mouth["center"]],
        "mouth_half_width": round((mouth["xmax"] - mouth["xmin"]) / 2, 5),
        "nose_tip": [round(x, 5) for x in nose],
        "chin": [round(x, 5) for x in chin],
        "skull_top": [round(x, 5) for x in top],
        "neck_bone_z": round(neck_z, 5),
        "head_bone_z": round(T.bone_world_head(rig, "head").z, 5),
        "loops": [{"n": l["n"], "center": [round(x, 4) for x in l["center"]], "verts": l["verts"]} for l in head_loops],
    }


# ---------------------------------------------------------------------------
# 西裝的分區：依原本貼圖的顏色，以 UV 島為單位
# ---------------------------------------------------------------------------
def load_image_pixels(path):
    import numpy as np
    img = bpy.data.images.load(path, check_existing=True)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    return px, w, h


def uv_islands(obj):
    """以「共用 UV 座標的邊」連起來的面＝一個 UV 島。回傳每個面的島編號。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    uv = bm.loops.layers.uv.active
    bm.faces.ensure_lookup_table()
    parent = list(range(len(bm.faces)))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for e in bm.edges:
        lf = e.link_faces
        if len(lf) != 2:
            continue
        f1, f2 = lf
        # 兩個面在這條邊上的 UV 一樣 → 同一個島
        def uvs(f):
            d = {}
            for l in f.loops:
                d[l.vert.index] = tuple(round(c, 5) for c in l[uv].uv)
            return d
        a, b = uvs(f1), uvs(f2)
        if all(a[v.index] == b[v.index] for v in e.verts):
            ra, rb = find(f1.index), find(f2.index)
            if ra != rb:
                parent[ra] = rb
    isl = [find(i) for i in range(len(bm.faces))]
    bm.free()
    return isl


def _dilate(mask, r):
    import numpy as np
    out = mask.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            out |= np.roll(np.roll(mask, dy, axis=0), dx, axis=1)
    return out


def _erode(mask, r):
    return ~_dilate(~mask, r)


def classify_suit(obj, tex_path):
    """
    每個面分成 suit（外套、褲子）、shirt（襯衫）、tie（領帶）。
    這件西裝的領帶是畫在襯衫正面的貼圖上（和領子、襯衫同一個 UV 島），所以逐面判斷：
      - 貼圖縮成 512 見方；藏青色（藍 - 紅 > 0.05）做「領帶遮罩」，再做閉運算把中間的白色斜紋也包進來；
      - 白色（亮度 > 0.42、彩度 < 0.3）做「襯衫遮罩」；
      - 每個面在 UV 上取角點、邊的中點、中心共 2n+1 點：領帶點 >= 1/3 → tie；襯衫點 >= 1/2 → shirt；其他 → suit。
    """
    import numpy as np
    px, w, h = load_image_pixels(tex_path)
    k = max(1, w // 512)
    small = px[:h - h % k, :w - w % k, :3].reshape(h // k, k, w // k, k, 3).mean(axis=(1, 3))
    sh, sw = small.shape[:2]
    R, G, B = small[..., 0], small[..., 1], small[..., 2]
    lum = 0.2126 * R + 0.7152 * G + 0.0722 * B
    mx = small.max(axis=2)
    mn = small.min(axis=2)
    sat = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0)
    tie = (B - R > 0.05) & (B > 0.18)
    tie = _erode(_dilate(tie, 4), 4)
    white = (lum > 0.42) & (sat < 0.3) & ~tie
    me = obj.data
    uv = me.uv_layers.active.data
    classes = []
    summary = {}
    for p in me.polygons:
        pts = [Vector(uv[li].uv) for li in p.loop_indices]
        n = len(pts)
        samples = pts + [(pts[i] + pts[(i + 1) % n]) / 2 for i in range(n)] + [sum(pts, Vector((0, 0))) / n]
        t_hits = w_hits = 0
        for u in samples:
            x = min(sw - 1, max(0, int((u.x % 1.0) * sw)))
            y = min(sh - 1, max(0, int((u.y % 1.0) * sh)))
            t_hits += bool(tie[y, x])
            w_hits += bool(white[y, x])
        m = len(samples)
        if t_hits * 3 >= m:
            cls = "tie"
        elif w_hits * 2 >= m:
            cls = "shirt"
        else:
            cls = "suit"
        classes.append(cls)
        summary[cls] = summary.get(cls, 0) + 1
    return classes, {"faces_per_class": summary, "texture": os.path.basename(tex_path),
                     "rule": "領帶：藍-紅>0.05 且藍>0.18，閉運算 4 像素（512 見方）；襯衫：亮度>0.42、彩度<0.3；逐面取樣 2n+1 點"}


def flatten_onto_neighbors(obj, part_index, shirt_index, ring_m=0.05, k=8):
    """
    把某一類的面（領帶）壓回旁邊的襯衫面上：領帶的每個頂點，取正面視圖（x、z）上最近的 k 個「襯衫頂點」，
    用距離倒數加權求它們的前後位置（y），只往後推（不往前拉）。領帶旁邊的側面（深色細條）也一起改成襯衫色。
    回傳移動的頂點數與最大位移（公尺）。
    """
    me = obj.data
    mw = obj.matrix_world
    inv = mw.inverted()
    part_verts = set()
    for p in me.polygons:
        if p.material_index == part_index:
            part_verts.update(p.vertices)
    # 領帶周圍一圈的面（至少兩個頂點在領帶上）也算進去，避免留下深色細條
    edge_faces = [p for p in me.polygons if p.material_index != part_index and p.material_index != shirt_index
                  and sum(1 for v in p.vertices if v in part_verts) >= 2]
    for p in edge_faces:
        p.material_index = part_index
        part_verts.update(p.vertices)
    co = {i: mw @ me.vertices[i].co for i in range(len(me.vertices))}
    if not part_verts:
        return {"moved": 0}
    xs = [co[i].x for i in part_verts]
    zs = [co[i].z for i in part_verts]
    x0, x1, z0, z1 = min(xs) - ring_m, max(xs) + ring_m, min(zs) - ring_m, max(zs) + ring_m
    shirt_verts = set()
    for p in me.polygons:
        if p.material_index == shirt_index:
            shirt_verts.update(v for v in p.vertices if v not in part_verts)
    ring = [i for i in shirt_verts if x0 <= co[i].x <= x1 and z0 <= co[i].z <= z1]
    moved, maxd = 0, 0.0
    for i in part_verts:
        p = co[i]
        near = sorted(ring, key=lambda j: (co[j].x - p.x) ** 2 + (co[j].z - p.z) ** 2)[:k]
        if not near:
            continue
        wsum = ysum = 0.0
        for j in near:
            d = math.hypot(co[j].x - p.x, co[j].z - p.z) + 1e-4
            wsum += 1.0 / d
            ysum += co[j].y / d
        y = ysum / wsum
        if y > p.y:  # 角色面向 -Y：y 變大＝往身體推
            maxd = max(maxd, y - p.y)
            me.vertices[i].co = inv @ Vector((p.x, y, p.z))
            moved += 1
    me.update()
    return {"part_vertices": len(part_verts), "edge_faces_recolored": len(edge_faces), "ring_vertices": len(ring),
            "moved": moved, "max_push_m": round(maxd, 4)}


def delete_and_patch(obj, part_index, shirt_index):
    """
    把某一類的面（領帶，連同旁邊深色的側面）刪掉，再用三角形把刪出來的洞補平（Beauty fill，不加新頂點），
    補上去的面算襯衫。壓平的做法在 Unity 的光線下還看得出領帶的輪廓（像領巾，R2 的排除清單），所以改成這樣。
    回傳刪掉的面數、洞的數量、補上的面數、還開著的洞。
    """
    me = obj.data
    part_verts = set()
    for p in me.polygons:
        if p.material_index == part_index:
            part_verts.update(p.vertices)
    for p in me.polygons:
        if p.material_index not in (part_index, shirt_index) and sum(1 for v in p.vertices if v in part_verts) >= 2:
            p.material_index = part_index
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    doomed = [f for f in bm.faces if f.material_index == part_index]
    outline = {v.index for f in doomed for v in f.verts}
    n_del = len(doomed)
    bmesh.ops.delete(bm, geom=doomed, context='FACES_ONLY')
    bm.verts.ensure_lookup_table()
    # 留下來的孤立頂點、邊刪掉
    loose_e = [e for e in bm.edges if not e.link_faces]
    bmesh.ops.delete(bm, geom=loose_e, context='EDGES')
    loose_v = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose_v, context='VERTS')
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    # 新的洞：兩端都是原本領帶輪廓上的頂點的邊界邊
    idx_map = {}
    new_bnd = [e for e in bm.edges if e.is_boundary]
    # bmesh 刪除後索引會變，用座標比對原本的輪廓頂點
    me_co = {tuple(round(c, 6) for c in me.vertices[i].co) for i in outline}
    cand = [e for e in new_bnd if all(tuple(round(c, 6) for c in v.co) in me_co for v in e.verts)]
    res = bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=cand)
    filled = res.get("geom", [])
    new_faces = [g for g in filled if isinstance(g, bmesh.types.BMFace)]
    for f in new_faces:
        f.material_index = shirt_index
        f.smooth = True
    bm.to_mesh(me)
    bm.free()
    me.update()
    still_open = len([1 for vs in T.boundary_loops(obj)])
    return {"deleted_faces": n_del, "hole_edges": len(cand), "patch_faces": len(new_faces), "boundary_loops_after": still_open}


def set_face_classes_as_material_index(obj, classes, order):
    for p, c in zip(obj.data.polygons, classes):
        p.material_index = order.index(c)


def palette_uv_for_cell(cell):
    g = T.PALETTE_GRID
    cx, cy = cell % g, cell // g
    return ((cx + 0.5) / g, (cy + 0.5) / g)


def assign_palette_uvs(obj, class_of_face):
    uvl = T.ensure_single_uv(obj)
    for p in obj.data.polygons:
        u, v = palette_uv_for_cell(T.PALETTE_CELLS[class_of_face(p)])
        for li in p.loop_indices:
            uvl.data[li].uv = (u, v)


def delete_faces(obj, predicate):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    doomed = [f for f in bm.faces if predicate(f)]
    n = len(doomed)
    bmesh.ops.delete(bm, geom=doomed, context='FACES')
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return n


# ---------------------------------------------------------------------------
# 頭髮：CC0 頭髮卡片 → 加厚 → 體素重建（不透明的一塊）→ 平滑 → 減面 → 全部權重給 head
# ---------------------------------------------------------------------------
def cut_face_window(hair, lm, margin_x=0.062, sweep_m=0.016):
    """把擋在臉前面的髮片切掉：臉的正前方（比眼睛前緣往後 2 公分以內）、切線以下、下巴以上、左右 6.2 公分以內。
    切線是斜的（側分的瀏海，成年人的髮型）：角色右側（x < 0）在眼睛上緣上方約 1 公分，左側在眉毛上方約 2 公分；
    兩側臉頰旁邊的頭髮保留。"""
    eye_z = (lm["eye_r"][2] + lm["eye_l"][2]) / 2
    brow_z = eye_z + 0.024
    chin_z = lm["chin"][2] - 0.02
    eye_y = lm["eye_l"][1]
    mw = hair.matrix_world

    def doomed(f):
        c = mw @ f.calc_center_median()
        z_cut = brow_z + 0.004 + sweep_m * (c.x / margin_x)
        return abs(c.x) < margin_x and chin_z < c.z < z_cut and c.y < eye_y + 0.02
    return delete_faces(hair, doomed)


def make_hair_block(hair, head_bone_name, target_tris, voxel_m=0.0055, thickness_m=0.006, lm=None, cut_face=False):
    select_only(hair)
    for m in list(hair.modifiers):
        hair.modifiers.remove(m)
    raw_tris = T.tri_count(hair)
    cut = cut_face_window(hair, lm) if (cut_face and lm) else 0
    sol = hair.modifiers.new("HB_Solidify", 'SOLIDIFY')
    sol.thickness = thickness_m
    sol.offset = 0.0
    sol.use_rim = True
    bpy.ops.object.modifier_apply(modifier=sol.name)
    rem = hair.modifiers.new("HB_Remesh", 'REMESH')
    rem.mode = 'VOXEL'
    rem.voxel_size = voxel_m
    rem.adaptivity = 0.0
    rem.use_smooth_shade = True
    bpy.ops.object.modifier_apply(modifier=rem.name)
    remeshed_tris = T.tri_count(hair)
    sm = hair.modifiers.new("HB_Smooth", 'SMOOTH')
    sm.factor = 0.6
    sm.iterations = 6
    bpy.ops.object.modifier_apply(modifier=sm.name)
    before, after = T.decimate_to(hair, target_tris)
    # 權重：全部給頭的骨頭
    for vg in list(hair.vertex_groups):
        hair.vertex_groups.remove(vg)
    g = hair.vertex_groups.new(name=head_bone_name)
    g.add(list(range(len(hair.data.vertices))), 1.0, 'REPLACE')
    for p in hair.data.polygons:
        p.use_smooth = True
    uvl = T.ensure_single_uv(hair)
    for l in uvl.data:
        l.uv = (0.5, 0.5)
    return {"source_tris": raw_tris, "cut_face_window_faces": cut, "remeshed_tris": remeshed_tris, "final_tris": after,
            "voxel_m": voxel_m, "thickness_m": thickness_m}


def select_only(obj):
    T.select_only(obj)


# ---------------------------------------------------------------------------
# 臉的 UV：正面平面投影（只給面向前方的頭部面），其他皮膚縮到純膚色的角落
# ---------------------------------------------------------------------------
def face_uv_mapping(lm):
    W = T.FACE_WINDOW_M
    zc = (lm["eye_r"][2] + lm["eye_l"][2]) / 2 - 0.02
    return {"W": W, "zc": zc}


def assign_face_uvs(proxy, lm, rig, front_dot=0.25):
    m = face_uv_mapping(lm)
    W, zc = m["W"], m["zc"]
    uvl = T.ensure_single_uv(proxy)
    chin_z = lm["chin"][2]
    mw = proxy.matrix_world
    nm = mw.to_3x3()
    n_face = 0
    for p in proxy.data.polygons:
        cen = mw @ p.center
        n = (nm @ p.normal).normalized()
        front = (-n.y) > front_dot and cen.z > chin_z - 0.004
        if front:
            n_face += 1
            for li in p.loop_indices:
                v = mw @ proxy.data.vertices[proxy.data.loops[li].vertex_index].co
                uvl.data[li].uv = (0.5 + v.x / W, 0.5 + (v.z - zc) / W)
        else:
            for li in p.loop_indices:
                uvl.data[li].uv = T.SKIN_PATCH_UV
    return {"face_polys": n_face, "W": W, "zc": round(zc, 5)}


def assign_eye_atlas_uvs(eyes, lm):
    """F3 的眼球：每顆眼球以自己最前面的點為中心，正面平面投影到臉部貼圖右上角的眼睛區。"""
    u0, v0, u1, v1 = T.EYE_ATLAS_RECT
    cu, cv = (u0 + u1) / 2, (v0 + v1) / 2
    half = (u1 - u0) / 2
    R = 0.0125  # 投影範圍的半徑（公尺），比眼球略大
    mw = eyes.matrix_world
    co = [mw @ v.co for v in eyes.data.vertices]
    # 分左右眼
    fronts = {}
    for side in (-1, 1):
        pts = [p for p in co if p.x * side > 0]
        fronts[side] = min(pts, key=lambda p: p.y)
    uvl = T.ensure_single_uv(eyes)
    for p in eyes.data.polygons:
        for li in p.loop_indices:
            v = co[eyes.data.loops[li].vertex_index]
            f = fronts[1 if v.x > 0 else -1]
            uvl.data[li].uv = (cu + (v.x - f.x) / R * half, cv + (v.z - f.z) / R * half)
    return {"eye_front_r": [round(x, 5) for x in fronts[-1]], "eye_front_l": [round(x, 5) for x in fronts[1]], "projection_radius_m": R}


# ---------------------------------------------------------------------------
# 一個變體（Paint：F1、F2；Eyes：F3）
# ---------------------------------------------------------------------------
def build_variant(spec, basemesh, rig, lm, variant, suit_name, shoe_name, eyes_name, licenses_note, mats):
    S = C.mpfb_services()
    ES, OS = S["ExportService"], S["ObjectService"]
    rep = {"variant": variant}
    root = ES.create_character_copy(basemesh, name_suffix="_" + variant)
    kids = OS.get_list_of_children(root)
    by_type = {}
    for k in kids:
        t = str(k.get("MPFB_GEN_object_type", "")) if hasattr(k, "get") else ""
        by_type.setdefault(t, []).append(k)
    proxy = next(k for k in kids if k.type == 'MESH' and spec["proxy"].replace(".proxy", "") in k.name)
    suit = next(k for k in kids if k.type == 'MESH' and suit_name in k.name)
    shoes = next(k for k in kids if k.type == 'MESH' and shoe_name in k.name)
    hair = next(k for k in kids if k.type == 'MESH' and spec["hair"].replace(".mhclo", "") in k.name)
    eyes = next((k for k in kids if k.type == 'MESH' and eyes_name and eyes_name in k.name), None)
    keep = {proxy, suit, shoes, hair}
    if variant == "Eyes" and eyes is not None:
        keep.add(eyes)
    for k in kids:
        if k.type == 'MESH' and k not in keep:
            bpy.data.objects.remove(k, do_unlink=True)
    bone_names = {b.name for b in root.data.bones}

    # 身體：套用刪除遮罩
    rep["proxy_masks_applied"] = T.apply_mask_modifiers(proxy)
    rep["proxy_tris_after_masks"] = T.tri_count(proxy)

    # 嘴（兩個開口）補起來；Paint 變體連眼睛也補（中心點往外推 2 公釐，貼近眼球的弧度）
    loops_now = T.boundary_loops(proxy)
    co = [proxy.matrix_world @ v.co for v in proxy.data.vertices]
    neck_z = lm["neck_bone_z"]
    mouth_loops, eye_loops = [], []
    for vs in loops_now:
        pts = [co[i] for i in vs]
        c = sum(pts, Vector()) / len(pts)
        if c.z < neck_z:
            continue
        (eye_loops if abs(c.x) > 0.012 else mouth_loops).append(vs)
    rep["filled_mouth_faces"] = T.fill_loops(proxy, mouth_loops, bulge_m=0.0)
    if variant == "Paint":
        rep["filled_eye_faces"] = T.fill_loops(proxy, eye_loops, bulge_m=0.002)
    rep["open_loops_after_fill"] = len([1 for vs in T.boundary_loops(proxy) if sum((proxy.matrix_world @ proxy.data.vertices[i].co).z for i in vs) / len(vs) > neck_z])
    rep["face_uv"] = assign_face_uvs(proxy, lm, root)
    T.set_single_material(proxy, mats[T.SLOT_SKIN])

    # 西裝：分區 → 拿掉部件 → 減面 → 色票
    suit_tex = None
    for m in suit.data.materials:
        if m and m.node_tree:
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image and "diffuse" in n.image.filepath.lower():
                    suit_tex = bpy.path.abspath(n.image.filepath)
    if suit_tex is None:
        S2 = C.mpfb_services()
        suit_tex = os.path.join(os.path.dirname(S2["AssetService"].find_asset_absolute_path(suit_name + ".mhclo", asset_subdir="clothes")), suit_name + "_diffuse.png")
    classes, cstats = classify_suit(suit, suit_tex)
    rep["suit_classes"] = cstats
    order = ["suit", "shirt", "tie", "lining"]
    suit.data.materials.clear()
    for o in order:
        suit.data.materials.append(bpy.data.materials.get("HB_tmp_" + o) or bpy.data.materials.new("HB_tmp_" + o))
    set_face_classes_as_material_index(suit, classes, order)
    # 拿掉部件：mode = "delete"（刪掉那些面）或 "recolor"（改成襯衫的顏色）
    removed = recolored = 0
    for part in spec.get("remove_parts", []):
        idx = order.index(part)
        if spec.get("remove_mode", "delete") == "patch":
            rep["suit_patch"] = delete_and_patch(suit, idx, order.index("shirt"))
        elif spec.get("remove_mode", "delete") == "flatten":
            rep["suit_flatten"] = flatten_onto_neighbors(suit, idx, order.index("shirt"))
            for poly in suit.data.polygons:
                if poly.material_index == idx:
                    poly.material_index = order.index("shirt")
                    recolored += 1
        elif spec.get("remove_mode", "delete") == "delete":
            removed += delete_faces(suit, lambda f, idx=idx: f.material_index == idx)
        else:
            for poly in suit.data.polygons:
                if poly.material_index == idx:
                    poly.material_index = order.index("shirt")
                    recolored += 1
    rep["suit_removed_faces"] = removed
    rep["suit_recolored_as_shirt"] = recolored
    rep["suit_decimate"] = T.decimate_to(suit, spec["suit_decimate_tris"])
    assign_palette_uvs(suit, lambda p: order[p.material_index])
    T.set_single_material(suit, mats[T.SLOT_CLOTH])

    # 鞋子：減面；鞋底（朝下的面）另外一格
    rep["shoes_decimate"] = T.decimate_to(shoes, spec["shoes_decimate_tris"])
    nm = shoes.matrix_world.to_3x3()
    assign_palette_uvs(shoes, lambda p: "sole" if (nm @ p.normal).normalized().z < -0.6 else "shoes")
    T.set_single_material(shoes, mats[T.SLOT_CLOTH])

    # 頭髮
    rep["hair"] = make_hair_block(hair, "head", spec["hair_target_tris"], lm=lm, cut_face=spec.get("hair_cut_face", False))
    T.set_single_material(hair, mats[T.SLOT_HAIR])

    # 眼球（F3）
    if variant == "Eyes" and eyes is not None:
        for m in list(eyes.modifiers):
            if m.type != 'ARMATURE':
                eyes.modifiers.remove(m)
        rep["eye_atlas"] = assign_eye_atlas_uvs(eyes, lm)
        T.set_single_material(eyes, mats[T.SLOT_SKIN])
        rep["eyes_tris"] = T.tri_count(eyes)

    # 合併：材質槽 0 皮膚、1 衣服、2 頭髮
    parts = [proxy, suit, shoes, hair] + ([eyes] if (variant == "Eyes" and eyes is not None) else [])
    for p in parts:
        T.ensure_single_uv(p)
        p.data.materials.clear()
    # 重新放材質並依原本的分類設定 material_index
    for p, slot in zip(parts, [T.SLOT_SKIN, T.SLOT_CLOTH, T.SLOT_CLOTH, T.SLOT_HAIR] + ([T.SLOT_SKIN] if len(parts) == 5 else [])):
        for m in mats:
            p.data.materials.append(m)
        for poly in p.data.polygons:
            poly.material_index = slot
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = proxy
    bpy.ops.object.join()
    body = proxy
    body.name = "%s_%s" % (spec["id"], variant)
    body.data.name = body.name
    # 骨架修改器只留一個、指向這副骨架
    arms = [m for m in body.modifiers if m.type == 'ARMATURE']
    for m in arms[1:]:
        body.modifiers.remove(m)
    if arms:
        arms[0].object = root
    for m in list(body.modifiers):
        if m.type != 'ARMATURE':
            body.modifiers.remove(m)

    # 靜止姿勢改成 T-pose（§3.3）：MPFB 的靜止姿勢是 A-pose（手臂約 45 度往下、腿微開），
    # Unity 的 Humanoid 拿靜止姿勢當基準，A-pose 會讓 Quaternius 的站姿變成兩腳大開、膝蓋外翻（2026-12-06 截圖發現）
    rep["t_pose"] = to_t_pose(root, body)

    # 面依材質槽排序：Unity 的子網格順序是 FBX 裡材質「第一次出現」的順序（合併時物件依名稱排，
    # 女的頭髮 bob02 排在西裝前面，第一次匯入時女、男的順序不一樣），排序後 0 皮膚、1 衣服、2 頭髮
    select_only(body)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.sort_elements(type='MATERIAL', elements={'FACE'})
    bpy.ops.object.mode_set(mode='OBJECT')
    first = []
    for poly in body.data.polygons:
        if poly.material_index not in first:
            first.append(poly.material_index)
    rep["material_first_appearance"] = first

    # 鞋底貼地：鞋子可能比腳底低（女的 shoes03 約 2 公分），整個角色（網格和骨頭）往上抬
    zmin = min((body.matrix_world @ v.co).z for v in body.data.vertices)
    rep["lift_m"] = round(max(0.0, -zmin), 5)
    if zmin < 0:
        lift = Matrix.Translation((0.0, 0.0, -zmin))
        body.data.transform(lift)
        select_only(root)
        bpy.ops.object.mode_set(mode='EDIT')
        for eb in root.data.edit_bones:
            eb.transform(lift)
        bpy.ops.object.mode_set(mode='OBJECT')
    root.name = "HB_Rig_%s_%s" % (spec["id"][-1], variant)

    # 權重
    T.keep_only_bone_groups(body, bone_names, keep_extra=("nipples",))
    T.limit_and_normalize(body)
    rep["weights"] = T.weight_stats(body, bone_names)
    rep["shape_keys"] = len(body.data.shape_keys.key_blocks) if body.data.shape_keys else 0
    if rep["shape_keys"]:
        raise RuntimeError("合併後的網格不應該有形狀鍵")
    # 三角形數（每個材質槽）
    body.data.calc_loop_triangles()
    per = [0, 0, 0]
    for t in body.data.loop_triangles:
        per[body.data.polygons[t.polygon_index].material_index] += 1
    rep["triangles"] = {"total": sum(per), "skin": per[0], "cloth": per[1], "hair": per[2]}
    rep["materials"] = [m.name for m in body.data.materials]

    # 穿衣檢查（合併後：皮膚的面 vs 衣服的面）
    cov = T.coverage_check(body, [body], root, body_face_filter=lambda p: p.material_index == T.SLOT_SKIN)
    rep["coverage"] = cov
    # 檢查完才拿掉乳頭群組（FBX 只輸出骨頭群組，這裡先拿掉讓檔案乾淨）
    if "nipples" in body.vertex_groups:
        body.vertex_groups.remove(body.vertex_groups["nipples"])
    return root, body, rep


def to_t_pose(root, body):
    """
    手臂（上臂、前臂、手）擺成水平往外、腿（大腿、小腿）擺成垂直往下，然後：
    網格套用骨架修改器（把這個姿勢烘進網格）→ 重新加骨架修改器 → 骨架「套用目前姿勢為靜止姿勢」。
    權重不變。回傳每根骨頭轉了幾度。
    """
    turned = {}
    select_only(root)
    bpy.ops.object.mode_set(mode='POSE')
    mw = root.matrix_world
    targets = []
    for side, sx in (("l", 1.0), ("r", -1.0)):   # 角色面向 -Y：左手在 +X
        targets += [("upperarm_" + side, Vector((sx, 0.0, 0.0))), ("lowerarm_" + side, Vector((sx, 0.0, 0.0))),
                    ("hand_" + side, Vector((sx, 0.0, 0.0))),
                    ("thigh_" + side, Vector((0.0, 0.0, -1.0))), ("calf_" + side, Vector((0.0, 0.0, -1.0)))]
    for name, target in targets:
        bpy.context.view_layer.update()
        pb = root.pose.bones[name]
        m = mw @ pb.matrix
        head = m.translation.copy()
        tail = mw @ pb.tail
        cur = (tail - head).normalized()
        q = cur.rotation_difference(target.normalized())
        turned[name] = round(math.degrees(q.angle), 2)
        newm = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ m
        pb.matrix = mw.inverted() @ newm
    bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode='OBJECT')
    # 網格：套用骨架修改器（姿勢烘進網格），再加回來
    select_only(body)
    arm = next(m for m in body.modifiers if m.type == 'ARMATURE')
    bpy.ops.object.modifier_apply(modifier=arm.name)
    mod = body.modifiers.new("Armature", 'ARMATURE')
    mod.object = root
    # 骨架：目前的姿勢變成靜止姿勢
    select_only(root)
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.select_all(action='SELECT')
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    return turned


def rotate_for_unity(root, body):
    """Unity 裡面向 +Z（軸向測試：-Z 前方、Y 上、烘焙空間轉換，再轉 180 度）。"""
    R = Matrix.Rotation(math.pi, 4, 'Z')
    body.data.transform(R)
    select_only(root)
    bpy.ops.object.mode_set(mode='EDIT')
    for eb in root.data.edit_bones:
        eb.transform(R)
    bpy.ops.object.mode_set(mode='OBJECT')


def export_fbx(root, body, path):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    root.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = root
    os.makedirs(os.path.dirname(path), exist_ok=True)
    ret = bpy.ops.export_scene.fbx(filepath=path, **FBX_KWARGS)
    return sorted(ret)


def main():
    opts = parse()
    spec = T.SPECS[opts["who"]]
    t0 = time.time()
    os.makedirs(T.OUT_TRIAL_DIR, exist_ok=True)
    out_json = os.path.join(T.OUT_TRIAL_DIR, spec["id"] + ".build.json")
    C.remove_if_exists(out_json)
    rep = {"step": "1-trial-build", "script": os.path.basename(__file__), "script_version": T.SCRIPT_VERSION,
           "blender": C.blender_info(), "spec": {k: v for k, v in spec.items()}}

    licenses = T.pack_licenses()
    records = [T.asset_record(spec["proxy"], "proxymeshes", licenses)]
    records += [T.asset_record(c, "clothes", licenses) for c in spec["clothes"]]
    records.append(T.asset_record(spec["hair"], "hair", licenses))
    records.append(T.asset_record("low-poly.mhclo", "eyes", licenses))
    rep["assets"] = records

    # 1. 身高
    if opts["skip-height"] is not None:
        hval, st = opts["skip-height"], None
    else:
        hval, st = T.find_height_value(spec["years"], spec["gender"], spec["stature_m"], spec["weight"], spec["muscle"])
    rep["height_value"] = round(hval, 6)

    # 2. 建人
    T.clear_scene()
    basemesh, macro = T.build_human(spec, hval, extra_bodyparts={"eyes": "low-poly.mhclo", "eyes_material_type": "MAKESKIN"})
    rep["macro"] = macro
    rep["age_years"] = spec["years"]
    rep["age_value"] = macro["age"]
    assert macro["age"] >= 0.5
    rep["age_years_back_converted"] = round(C.age_value_to_years(macro["age"]), 3)
    rep["stature_barefoot_m"] = round(T.stature_of(basemesh), 4)
    rig = T.related(basemesh, "Skeleton")
    proxy = T.related(basemesh, "Proxymeshes")
    lm = face_landmarks(proxy, rig)
    rep["landmarks"] = {k: v for k, v in lm.items() if k != "loops"}
    rep["landmarks"]["open_loops"] = [{"n": l["n"], "center": l["center"]} for l in lm["loops"]]

    mats = [T.make_material(n, (0.8, 0.8, 0.8)) for n in T.MATERIAL_NAMES]
    suit_name = spec["clothes"][0].replace(".mhclo", "")
    shoe_name = spec["clothes"][1].replace(".mhclo", "")
    variants = {}
    for variant in ("Paint", "Eyes"):
        root, body, vrep = build_variant(spec, basemesh, rig, lm, variant, suit_name, shoe_name, "low-poly", None, mats)
        vrep["mesh_name"] = body.name
        variants[variant] = (root, body, vrep)
        if not vrep["coverage"]["passed"]:
            rep["variants"] = {k: v[2] for k, v in variants.items()}
            rep["passed"] = False
            C.write_json(out_json, rep)
            raise SystemExit("穿衣檢查沒通過：%s %s" % (variant, vrep["coverage"]["uncovered_counts"]))

    # 3. 刪掉 MPFB 原本的物件，只留兩個變體；存算圖用的 .blend（還沒轉向，面向 Blender 的 -Y）
    S = C.mpfb_services()
    orig_root = rig
    for k in S["ObjectService"].get_list_of_children(orig_root):
        bpy.data.objects.remove(k, do_unlink=True)
    bpy.data.objects.remove(orig_root, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images):
        for block in list(coll):
            if block.users == 0:
                coll.remove(block)
    for variant, (root, body, vrep) in variants.items():
        root["hb_coverage_passed"] = bool(vrep["coverage"]["passed"])
        root["hb_variant"] = variant
        body["hb_coverage_passed"] = bool(vrep["coverage"]["passed"])
    blend_path = os.path.join(T.OUT_TRIAL_DIR, spec["id"] + ".blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path, check_existing=False, compress=True)
    rep["blend"] = blend_path

    # 4. 貼圖（臉 F1／F2／F3、色票）
    tex_dir = os.path.join(T.UNITY_TRIAL_DIR, "Textures")
    rep["textures"] = TX.write_all(spec, lm, face_uv_mapping(lm), variants["Eyes"][2].get("eye_atlas"), tex_dir)

    # 5. 轉向、輸出 FBX
    rep["fbx"] = {}
    for variant, (root, body, vrep) in variants.items():
        rotate_for_unity(root, body)
        path = os.path.join(T.UNITY_TRIAL_DIR, "%s_%s.fbx" % (spec["id"], variant))
        ret = export_fbx(root, body, path)
        rep["fbx"][variant] = {"path": path, "return": ret, "sha256": C.sha256_file(path), "bytes": os.path.getsize(path)}
    rep["variants"] = {k: v[2] for k, v in variants.items()}
    rep["fbx_kwargs"] = {k: (sorted(v) if isinstance(v, set) else v) for k, v in FBX_KWARGS.items()}
    rep["seconds"] = round(time.time() - t0, 1)
    rep["passed"] = all(v[2]["coverage"]["passed"] for v in variants.values())
    C.write_json(out_json, rep)
    print("完成", spec["id"], "三角形：", {k: v[2]["triangles"] for k, v in variants.items()})


main()
