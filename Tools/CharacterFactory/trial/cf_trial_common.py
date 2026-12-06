# -*- coding: utf-8 -*-
"""
Homebound 乘客角色工廠：第 1 步「A 案試作」的共用函式（在 Blender 背景模式裡執行）。

用途：
  - 路徑、規格（一女一男）、色票。
  - 建人：MPFB 的 HumanService.deserialize_from_dict（年齡一律經過 cf_smoke_common 的成年護欄）。
  - 身高：用二分法找 MPFB 的 height 滑桿，讓「赤腳、靜止姿勢、頭頂到腳底」等於指定的身高。
  - 網格處理：套用衣服的刪除遮罩（被衣服蓋住的身體三角形刪掉）、減面、補洞、臉的平面 UV、衣服對到色票格、
    頭髮（CC0 頭髮卡片加厚後用體素重建成不透明的髮塊）、權重 clean → limit_total(4) → normalize_all。
  - 穿衣檢查（內容規則 §3.11）：身體的軀幹、臀部、大腿、胸部一定要被衣服蓋住，腳要有鞋子；
    沒通過就丟出例外，算圖的腳本一定先呼叫這個檢查（沒穿好衣服絕不算圖）。

授權：
  - 建人、穿衣、輸出的呼叫方式照 MPFB 範例腳本（script_samples/*.py，GPL-3.0-or-later）與冒煙測試的寫法改寫；
    本資料夾的腳本只當內部工具用，不隨遊戲發佈。要對外發佈時，視為 GPL-3.0-or-later。
  - 用到的素材都在 makehuman_system_assets（CC0）裡，輸出的部件另外寫來源紀錄（provenance）。

內容規則：
  - 乘客一律 25 歲以上（滑桿值 >= 0.5，assert）；不用 MPFB 的隨機功能和「New human」的年齡預設。
  - 不開視窗、不算沒穿衣服的身體；這個檔案本身不算圖。
"""

import json
import math
import os
import sys

sys.dont_write_bytecode = True  # 不在 trial 資料夾留下 __pycache__（這個資料夾會進 git）
TRIAL_DIR = os.path.dirname(os.path.abspath(__file__))
FACTORY_DIR = os.path.dirname(TRIAL_DIR)
sys.path.insert(0, os.path.join(FACTORY_DIR, "smoke"))
import cf_smoke_common as C  # noqa: E402

import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Vector, Matrix  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

SCRIPT_VERSION = "trial-1"
REPO_DIR = os.path.dirname(os.path.dirname(FACTORY_DIR))          # <repo>（FACTORY_DIR = <repo>/Tools/CharacterFactory）
OUT_TRIAL_DIR = os.path.join(FACTORY_DIR, "out", "trial")          # 中間產物（不進 git）
UNITY_TRIAL_DIR = os.path.join(REPO_DIR, "Homebound", "Assets", "Homebound", "Characters", "Passengers", "Trial")
PACK_NAME = "makehuman_system_assets"
CC0_HEADER = "explicitly released as CC0"
MAX_INFLUENCES = 4

# 材質槽的順序固定（Unity 端照子網格的索引指定 MToon10 材質）：0 皮膚／臉、1 衣服、2 頭髮
SLOT_SKIN, SLOT_CLOTH, SLOT_HAIR = 0, 1, 2
MATERIAL_NAMES = ("HB_Mat_Passenger_Skin", "HB_Mat_Passenger_Cloth", "HB_Mat_Passenger_Hair")

# 衣服的色票：4×4 格，每格 8 像素（Unity 端關掉 mipmap、用最近點取樣）
PALETTE_GRID = 4
PALETTE_CELL_PX = 8
PALETTE_CELLS = {"suit": 0, "shirt": 1, "tie": 2, "shoes": 3, "sole": 4, "lining": 5}

# 臉的貼圖：正面平面投影，視窗 W 公尺見方；身體其他部分的 UV 都縮到「純膚色」的角落
FACE_TEX_PX = 1024
FACE_WINDOW_M = 0.24
SKIN_PATCH_UV = (0.03, 0.03)
# F3 的眼球（MPFB 低面數眼睛）用的貼圖區（臉部貼圖右上角）
EYE_ATLAS_RECT = (0.80, 0.80, 0.98, 0.98)


# ---------------------------------------------------------------------------
# 規格
# ---------------------------------------------------------------------------
SPECS = {
    "F": {
        "id": "HB_Trial_F",
        "label": "女 28 歲 1.63 m（F_PantSuit01 的近似）",
        "gender": 0.0, "years": 28.0, "stature_m": 1.63,
        "weight": 0.5, "muscle": 0.5,
        "proxy": "female1605.proxy",
        # 西裝外套＋襯衫＋直筒褲：系統包沒有女性西裝外套，借用 male_elegantsuit01（CC0；MPFB 會照她的身材擬合），
        # 領帶畫在襯衫正面的貼圖上，刪掉那些面再用三角形補平（remove_mode = patch；flatten、delete 是試過的做法，留著對照）
        "clothes": ["male_elegantsuit01.mhclo", "shoes03.mhclo"],
        "remove_parts": ["tie"],
        "remove_mode": "patch",
        "hair": "bob02.mhclo",
        "hair_cut_face": True,
        "hair_style": "bob",
        "suit_decimate_tris": 4200,
        "shoes_decimate_tris": 700,
        "hair_target_tris": 1600,
        "palette": {"suit": "#2b3140", "shirt": "#f3f1ec", "tie": "#2b3140", "shoes": "#1b1b1e", "sole": "#141414", "lining": "#20232c"},
        "skin": {"lit": "#f2d6c4", "shade": "#d9a891"},
        "hair_color": {"lit": "#2a201b", "shade": "#15100d"},
        "iris": "#4a3426",
    },
    "M": {
        "id": "HB_Trial_M",
        "label": "男 45 歲 1.74 m（M_Suit01 的近似）",
        "gender": 1.0, "years": 45.0, "stature_m": 1.74,
        "weight": 0.55, "muscle": 0.5,
        "proxy": "male1591.proxy",
        "clothes": ["male_elegantsuit01.mhclo", "shoes04.mhclo"],
        "remove_parts": [],
        "hair": "short02.mhclo",
        "hair_style": "sidepart",
        "suit_decimate_tris": 4400,
        "shoes_decimate_tris": 700,
        "hair_target_tris": 1400,
        "palette": {"suit": "#262a33", "shirt": "#eef2f6", "tie": "#5b2f3a", "shoes": "#15151a", "sole": "#101010", "lining": "#1c1f26"},
        "skin": {"lit": "#e8c4a6", "shade": "#c79a7e"},
        "hair_color": {"lit": "#1d1a18", "shade": "#0e0c0b"},
        "iris": "#3a2a20",
    },
}


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def srgb_to_linear(c):
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


# ---------------------------------------------------------------------------
# 一般
# ---------------------------------------------------------------------------
def clear_scene():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.armatures):
        for block in list(coll):
            if block.users == 0:
                coll.remove(block)


def select_only(obj):
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def tri_count(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def evaluated_world_coords(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    me = ev.to_mesh()
    pts = [obj.matrix_world @ v.co for v in me.vertices]
    ev.to_mesh_clear()
    return pts


def pack_licenses():
    S = C.mpfb_services()
    path = os.path.join(S["LocationService"].get_user_data("packs"), PACK_NAME + ".json")
    with open(path, "r", encoding="utf-8") as f:
        return json.load(f)


def file_has_cc0_header(path):
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        return CC0_HEADER in f.read(2000)


def asset_record(filename, subdir, licenses):
    """一項 CC0 素材的來源紀錄；不是確認過的 CC0 就丟出例外。"""
    S = C.mpfb_services()
    path = S["AssetService"].find_asset_absolute_path(filename, asset_subdir=subdir)
    name = os.path.splitext(os.path.basename(filename))[0]
    meta = licenses.get(name)
    rec = {"file": filename, "subdir": subdir, "path": path, "pack": PACK_NAME if meta else None,
           "license": (meta or {}).get("license"), "author": (meta or {}).get("author"),
           "file_header_says_cc0": bool(path and file_has_cc0_header(path)),
           "url": "https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html"}
    if not path or not meta or str(meta.get("license")).upper() != "CC0" or not rec["file_header_says_cc0"]:
        raise RuntimeError("素材不是確認過的 CC0：%s" % rec)
    return rec


# ---------------------------------------------------------------------------
# 建人
# ---------------------------------------------------------------------------
def stature_of(basemesh):
    """赤腳、靜止姿勢：身體網格（遮掉輔助幾何）的頭頂到腳底（公尺）。
    加了低面數拓樸或衣服之後，basemesh 會多出「Hide base mesh」和衣服的刪除遮罩，量的時候暫時關掉（只留遮輔助幾何的那個）。"""
    toggled = []
    for m in basemesh.modifiers:
        if m.type == 'MASK' and m.name != "Hide helpers" and m.show_viewport:
            m.show_viewport = False
            toggled.append(m)
    try:
        zs = [p.z for p in evaluated_world_coords(basemesh)]
    finally:
        for m in toggled:
            m.show_viewport = True
    return max(zs) - min(zs)


def find_height_value(years, gender, stature_m, weight=0.5, muscle=0.5, iterations=16):
    """二分法找 height 滑桿；回傳 (滑桿值, 量到的身高)。每次都從頭建人（年齡經過成年護欄）。"""
    S = C.mpfb_services()
    lo, hi = 0.0, 1.0
    best = None
    for _ in range(iterations):
        mid = (lo + hi) / 2.0
        clear_scene()
        macro = C.default_macro(S["TargetService"], years=years, gender=gender, weight=weight, height=mid, muscle=muscle)
        b = S["HumanService"].create_human(macro_detail_dict=macro)
        st = stature_of(b)
        best = (mid, st)
        if st < stature_m:
            lo = mid
        else:
            hi = mid
    clear_scene()
    return best


def build_human(spec, height_value, extra_bodyparts=None):
    """用 MPFB 建人：成年護欄、game_engine 骨架、低面數拓樸、衣服（GAMEENGINE 材質，才讀得到貼圖路徑）、頭髮。"""
    S = C.mpfb_services()
    HS, TS = S["HumanService"], S["TargetService"]
    info = HS._create_default_human_info_dict()
    macro = C.default_macro(TS, years=spec["years"], gender=spec["gender"], weight=spec["weight"],
                            height=height_value, muscle=spec["muscle"])
    assert macro["age"] >= C.ADULT_MIN_AGE_VALUE, "年齡滑桿 < 0.5"
    info["phenotype"] = macro
    info["rig"] = "game_engine"
    info["proxy"] = spec["proxy"]
    info["clothes"] = list(spec["clothes"])
    info["clothes_material_type"] = "GAMEENGINE"
    info["hair"] = spec["hair"]
    for k, v in (extra_bodyparts or {}).items():
        info[k] = v
    settings = HS.get_default_deserialization_settings()
    settings["subdiv_levels"] = 0
    basemesh = HS.deserialize_from_dict(info, settings)
    minors = C.minor_macro_targets(basemesh, TS)
    if minors:
        raise RuntimeError("成年護欄：出現 baby/child 形狀鍵 %s" % minors)
    return basemesh, macro


def related(basemesh, type_name):
    S = C.mpfb_services()
    return S["ObjectService"].find_object_of_type_amongst_nearest_relatives(basemesh, type_name)


def bone_world_head(rig, name):
    return rig.matrix_world @ rig.data.bones[name].head_local


# ---------------------------------------------------------------------------
# 網格工具
# ---------------------------------------------------------------------------
def apply_mask_modifiers(obj):
    """套用衣服的刪除遮罩（被衣服蓋住的身體頂點刪掉）。"""
    applied = []
    for m in list(obj.modifiers):
        if m.type == 'MASK':
            select_only(obj)
            bpy.ops.object.modifier_apply(modifier=m.name)
            applied.append(m.name)
    return applied


def decimate_to(obj, target_tris):
    """Collapse 減面到大約 target_tris 個三角形（權重、UV 會一起內插）。"""
    before = tri_count(obj)
    if before <= target_tris:
        return before, before
    select_only(obj)
    mod = obj.modifiers.new("HB_Decimate", 'DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = max(0.02, min(1.0, target_tris / float(before)))
    mod.use_collapse_triangulate = True
    # 骨架修改器之前先減面
    while obj.modifiers.find(mod.name) > 0:
        bpy.ops.object.modifier_move_up(modifier=mod.name)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return before, tri_count(obj)


def boundary_loops(obj):
    """回傳網格的邊界迴圈（每個迴圈是頂點索引的集合）。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    edges = [e for e in bm.edges if e.is_boundary]
    adj = {}
    for e in edges:
        for v in e.verts:
            adj.setdefault(v.index, set()).update(x.index for x in e.verts)
    seen, loops = set(), []
    for start in adj:
        if start in seen:
            continue
        comp, stack = set(), [start]
        while stack:
            i = stack.pop()
            if i in comp:
                continue
            comp.add(i)
            stack.extend(j for j in adj[i] if j not in comp)
        seen |= comp
        loops.append(comp)
    bm.free()
    return loops


def fill_loops(obj, loop_vertex_sets, bulge_m=0.0):
    """把指定的邊界迴圈補起來（n 邊形→中心點扇形），中心點往外推 bulge_m（沿補面法線），權重照迴圈平均。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    deform = bm.verts.layers.deform.verify()
    created = 0
    for vs in loop_vertex_sets:
        edges = [e for e in bm.edges if e.is_boundary and e.verts[0].index in vs and e.verts[1].index in vs]
        res = bmesh.ops.holes_fill(bm, edges=edges, sides=0)
        faces = res.get("faces", [])
        if not faces:
            continue
        poked = bmesh.ops.poke(bm, faces=faces)
        for v in poked.get("verts", []):
            ring = [e.other_vert(v) for e in v.link_edges]
            # 權重：迴圈的平均
            acc = {}
            for r in ring:
                for g, w in r[deform].items():
                    acc[g] = acc.get(g, 0.0) + w / len(ring)
            v[deform].clear()
            for g, w in acc.items():
                v[deform][g] = w
            if bulge_m:
                n = Vector()
                for f in v.link_faces:
                    n += f.normal
                if n.length > 0:
                    v.co += n.normalized() * bulge_m
        created += len(faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return created


def ensure_single_uv(obj, name="UVMap"):
    layers = obj.data.uv_layers
    if len(layers) == 0:
        layers.new(name=name)
    while len(layers) > 1:
        layers.remove(layers[-1])
    layers[0].name = name
    layers.active = layers[0]
    return layers[0]


def set_single_material(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.material_index = 0


def make_material(name, rgb):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1.0)
    return mat


def keep_only_bone_groups(obj, bone_names, keep_extra=()):
    for vg in list(obj.vertex_groups):
        if vg.name not in bone_names and vg.name not in keep_extra:
            obj.vertex_groups.remove(vg)


def limit_and_normalize(obj):
    """冒煙測試確認過的順序：clean → limit_total(4) → normalize_all（只動骨頭群組）。"""
    select_only(obj)
    bpy.ops.object.vertex_group_clean(group_select_mode='BONE_DEFORM', limit=0.0, keep_single=True)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='BONE_DEFORM', limit=MAX_INFLUENCES)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='BONE_DEFORM', lock_active=False)


def weight_stats(obj, bone_names):
    idx = {vg.index: vg.name for vg in obj.vertex_groups}
    max_inf, unweighted, max_dev = 0, 0, 0.0
    for v in obj.data.vertices:
        ws = [g.weight for g in v.groups if idx.get(g.group) in bone_names and g.weight > 0.0]
        max_inf = max(max_inf, len(ws))
        if not ws:
            unweighted += 1
        else:
            max_dev = max(max_dev, abs(sum(ws) - 1.0))
    return {"max_influences": max_inf, "unweighted_vertices": unweighted, "max_abs_sum_minus_1": round(max_dev, 7)}


def dominant_bone(v, idx_to_name, bone_names):
    best, bw = None, 0.0
    for g in v.groups:
        n = idx_to_name.get(g.group)
        if n in bone_names and g.weight > bw:
            best, bw = n, g.weight
    return best


# ---------------------------------------------------------------------------
# 穿衣檢查（算圖前一定要通過）
# ---------------------------------------------------------------------------
COVER_REQUIRED_BONES = ("pelvis", "spine_01", "spine_02", "thigh_l", "thigh_r")
COVER_UPPER_CHEST_BONE = "spine_03"
COVER_FEET_BONES = ("foot_l", "foot_r", "ball_l", "ball_r")
COVER_RAY_M = 0.09
NECKLINE_ALLOW_M = 0.06


def coverage_check(body_obj, cloth_objs, rig, body_face_filter=None, extra_group="nipples"):
    """
    身體（皮膚）的每個頂點：主要權重在骨盆、腰、大腿 → 一定要被衣服蓋住；
    上胸（spine_03）在脖子骨頭往下 6 公分以下的 → 一定要蓋住（領口附近可以露出）；
    腳（foot、ball）→ 一定要被鞋子蓋住；乳頭頂點群組 → 一定要蓋住。
    「蓋住」：從頂點沿法線往外 9 公分內（或往內 1 公分起算）打得到衣服網格。
    body_face_filter：只看這些多邊形的頂點（合併成一個物件之後，用材質槽挑出皮膚）。
    回傳結果 dict；result["passed"] 為 False 時呼叫端不可以算圖。
    """
    # 用物件本身的網格資料（靜止姿勢、沒有形狀鍵，和評估後相同；評估後的網格不一定保留頂點群組）
    verts, polys = [], []
    for co in cloth_objs:
        me = co.data
        base = len(verts)
        verts.extend(co.matrix_world @ v.co for v in me.vertices)
        if body_face_filter is not None and co == body_obj:
            # 合併後的網格：只有衣服（材質槽 1）算「蓋住」；頭髮不算
            polys.extend([base + i for i in p.vertices] for p in me.polygons if p.material_index == SLOT_CLOTH)
        else:
            polys.extend([base + i for i in p.vertices] for p in me.polygons)
    if not polys:
        return {"passed": False, "reason": "沒有衣服網格"}
    bvh = BVHTree.FromPolygons(verts, polys)

    bone_names = {b.name for b in rig.data.bones}
    neck_z = bone_world_head(rig, "neck_01").z
    if body_obj.data.shape_keys:
        raise RuntimeError("穿衣檢查：身體網格有形狀鍵，要先烘掉")
    me = body_obj.data
    idx_to_name = {vg.index: vg.name for vg in body_obj.vertex_groups}
    extra_index = body_obj.vertex_groups[extra_group].index if extra_group in body_obj.vertex_groups else None
    use_verts = None
    if body_face_filter is not None:
        use_verts = set()
        for p in me.polygons:
            if body_face_filter(p):
                use_verts.update(p.vertices)
    counts = {}
    uncovered = {}
    for v in me.vertices:
        if use_verts is not None and v.index not in use_verts:
            continue
        name = dominant_bone(v, idx_to_name, bone_names)
        p = body_obj.matrix_world @ v.co
        n = (body_obj.matrix_world.to_3x3() @ v.normal).normalized()
        is_extra = extra_index is not None and any(g.group == extra_index and g.weight > 0.01 for g in v.groups)
        region = None
        if is_extra:
            region = "nipples"
        elif name in COVER_REQUIRED_BONES:
            region = name
        elif name == COVER_UPPER_CHEST_BONE and p.z < neck_z - NECKLINE_ALLOW_M:
            region = "spine_03(neckline 以下)"
        elif name in COVER_FEET_BONES:
            region = "feet"
        if region is None:
            continue
        counts[region] = counts.get(region, 0) + 1
        start = p - n * 0.01
        hit = bvh.ray_cast(start, n, COVER_RAY_M + 0.01)
        if hit[0] is None:
            uncovered.setdefault(region, []).append([round(x, 4) for x in p])
    result = {
        "checked_vertices": counts,
        "uncovered_counts": {k: len(v) for k, v in uncovered.items()},
        "uncovered_examples": {k: v[:5] for k, v in uncovered.items()},
        "rule": "軀幹（pelvis、spine_01、spine_02、spine_03 的領口以下）、大腿、乳頭頂點群組、腳：沿法線 9 公分內要打到衣服或鞋子",
    }
    # 被衣服蓋住、已經刪掉的身體頂點不在這裡（看不到），所以只要求「剩下的都蓋住」；
    # 另外要求皮膚頂點真的存在（手、頭），避免拿錯物件時空集合也算通過
    result["skin_vertices"] = len(use_verts) if use_verts is not None else len(me.vertices)
    result["passed"] = (not uncovered) and result["skin_vertices"] > 0
    return result


def require_clothed(result, what):
    if not result.get("passed"):
        raise RuntimeError("穿衣檢查沒通過，不算圖（%s）：%s" % (what, json.dumps(result.get("uncovered_counts"), ensure_ascii=False)))
