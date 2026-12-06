# -*- coding: utf-8 -*-
"""
第 0 步 0.3（建置與輸出）：背景模式用 MPFB 建一個成年人、加 game_engine 骨架、穿一套 CC0 衣服，輸出 FBX。

用途：
  - 流程參考 MPFB 範例 script_samples/10_complete_character_export_fbx.py（MPFB 程式碼是 GPL-3.0-or-later），
    改成不用介面、可以重跑、路徑用參數。和範例不同的地方：
      * 年齡一律從「歲數」換算（cf_smoke_common.adult_age_value，25 歲以上、滑桿值 >= 0.5），
        建好之後檢查 MPFB 載入的 macro 形狀鍵沒有 baby、child。
      * 不設皮膚材質（這一步不需要；素體貼圖不載入、不看）。
      * 衣服的 subdiv_levels = 0（遊戲用，不加細分）。
      * 每件衣服先對照素材包 JSON 確認是 CC0 才穿。
      * 輸出前在「輸出用的複本」上把每個頂點的骨頭權重限制在 4 個以內並正規化（先記錄原始數字）。
      * FBX 參數用設計文件 §4.8 的參考值，呼叫前先對照 bpy.ops.export_scene.fbx 的屬性清單驗證。
  - 驗證（骨頭 53 根、名稱、權重）在另一個乾淨的 Blender 程序裡重新匯入 FBX 再檢查：s03_verify_fbx.py。

用法：
  blender.exe --background --python-exit-code 1 --python s03_build_export_fbx.py -- \
      [--years 28] [--gender 0.0] [--clothes female_casualsuit01.mhclo,shoes01.mhclo] \
      [--fbx <輸出的 FBX>] [--out <json>]
  預設輸出：Tools/CharacterFactory/out/smoke/smoke_F28_casualsuit01.fbx 與 build_fbx.json

內容規則：不算圖、不截圖；只輸出 FBX、JSON 與數字。
"""

import json
import os
import sys

sys.dont_write_bytecode = True  # 不在 smoke 資料夾留下 __pycache__（這個資料夾會進 git）
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_smoke_common as C  # noqa: E402

import bpy  # noqa: E402

PACK_NAME = "makehuman_system_assets"
CC0_HEADER = "explicitly released as CC0"
MAX_INFLUENCES = 4

# 設計文件 §4.8 的 FBX 參考值（embed_textures 另外加上，確保不嵌入貼圖）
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
    opts = {
        "years": "28",
        "gender": "0.0",
        "clothes": "female_casualsuit01.mhclo,shoes01.mhclo",
        "fbx": os.path.join(C.SMOKE_OUT_DIR, "smoke_F28_casualsuit01.fbx"),
        "out": os.path.join(C.SMOKE_OUT_DIR, "build_fbx.json"),
    }
    i = 0
    while i < len(args):
        key = args[i].lstrip("-")
        if key not in opts:
            raise SystemExit("不認得的參數：%s" % args[i])
        opts[key] = args[i + 1]
        i += 2
    opts["years"] = float(opts["years"])
    opts["gender"] = float(opts["gender"])
    opts["clothes"] = [c.strip() for c in opts["clothes"].split(",") if c.strip()]
    return opts


def clear_scene():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)


def validate_fbx_kwargs():
    props = bpy.ops.export_scene.fbx.get_rna_type().properties
    problems = []
    for key, value in FBX_KWARGS.items():
        if key not in props:
            problems.append("沒有這個參數：" + key)
            continue
        p = props[key]
        if p.type == 'ENUM':
            items = {item.identifier for item in p.enum_items}
            values = value if isinstance(value, (set, frozenset)) else {value}
            bad = [v for v in values if v not in items]
            if bad:
                problems.append("%s 的值不合法：%s（可用：%s）" % (key, bad, sorted(items)))
    return problems


def pack_licenses(LocationService):
    path = os.path.join(LocationService.get_user_data("packs"), PACK_NAME + ".json")
    with open(path, "r", encoding="utf-8") as f:
        return json.load(f)


def file_has_cc0_header(path):
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        head = f.read(2000)
    return CC0_HEADER in head


def bone_weight_stats(obj, bone_names):
    """只看名稱是骨頭的頂點群組；回傳最多影響數、超過 4 的頂點數、權重總和偏差、沒有權重的頂點數。"""
    idx_to_name = {vg.index: vg.name for vg in obj.vertex_groups}
    max_inf = 0
    over = 0
    unweighted = 0
    max_dev = 0.0
    hist = {}
    for v in obj.data.vertices:
        ws = [g.weight for g in v.groups if idx_to_name.get(g.group) in bone_names and g.weight > 0.0]
        n = len(ws)
        hist[n] = hist.get(n, 0) + 1
        max_inf = max(max_inf, n)
        if n > MAX_INFLUENCES:
            over += 1
        if n == 0:
            unweighted += 1
        else:
            max_dev = max(max_dev, abs(sum(ws) - 1.0))
    return {
        "vertices": len(obj.data.vertices),
        "max_influences": max_inf,
        "vertices_over_4": over,
        "unweighted_vertices": unweighted,
        "max_abs_sum_minus_1": round(max_dev, 7),
        "influence_histogram": {str(k): hist[k] for k in sorted(hist)},
        "non_bone_vertex_groups": len([vg for vg in obj.vertex_groups if vg.name not in bone_names]),
    }


def limit_and_normalize(obj):
    """在輸出用的複本上：清掉 0 權重 -> 每頂點最多 4 個骨頭 -> 正規化（只動骨頭群組）。"""
    bpy.ops.object.mode_set(mode='OBJECT') if bpy.context.object and bpy.context.object.mode != 'OBJECT' else None
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.vertex_group_clean(group_select_mode='BONE_DEFORM', limit=0.0, keep_single=False)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='BONE_DEFORM', limit=MAX_INFLUENCES)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='BONE_DEFORM', lock_active=False)


def tri_count(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def world_bbox(obj):
    """網格（評估後，骨架在靜止姿勢）在世界座標的包圍盒，單位公尺；給驗證腳本比對網格有沒有跟骨架對齊。"""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    me = ev.to_mesh()
    pts = [obj.matrix_world @ v.co for v in me.vertices]
    ev.to_mesh_clear()
    return {"min": [round(min(p[i] for p in pts), 6) for i in range(3)],
            "max": [round(max(p[i] for p in pts), 6) for i in range(3)]}


def main():
    opts = parse()
    out = opts["out"]
    C.remove_if_exists(out)
    C.remove_if_exists(opts["fbx"])
    result = {"step": "0.3-build", "blender": C.blender_info(), "options": {k: opts[k] for k in ("years", "gender", "clothes")}}

    S = C.mpfb_services()
    HumanService, AssetService = S["HumanService"], S["AssetService"]
    ExportService, ObjectService = S["ExportService"], S["ObjectService"]
    LocationService, TargetService = S["LocationService"], S["TargetService"]

    problems = validate_fbx_kwargs()
    result["fbx_kwargs_problems"] = problems
    if problems:
        result["passed"] = False
        C.write_json(out, result)
        raise SystemExit("FBX 參數不合法：%s" % problems)

    clear_scene()

    # 1. 素體（成年護欄）
    macro = C.default_macro(TargetService, years=opts["years"], gender=opts["gender"])
    result["macro"] = macro
    result["age_years"] = opts["years"]
    result["age_value"] = macro["age"]
    basemesh = HumanService.create_human(macro_detail_dict=macro)
    minors = C.minor_macro_targets(basemesh, TargetService)
    result["macro_targets_loaded"] = C.macro_target_values(basemesh, TargetService)
    result["minor_macro_targets"] = minors
    if minors:
        result["passed"] = False
        C.write_json(out, result)
        raise SystemExit("成年護欄：出現 baby/child 形狀鍵 %s" % minors)

    # 2. 骨架
    rig = HumanService.add_builtin_rig(basemesh, "game_engine")
    rig_json = os.path.join(LocationService.get_mpfb_data("rigs"), "standard", "rig.game_engine.json")
    with open(rig_json, "r", encoding="utf-8") as f:
        rig_def = json.load(f)
    result["rig_json"] = rig_json
    result["rig_json_bone_count"] = len(rig_def)
    result["rig_bone_count_in_blender"] = len(rig.data.bones)
    result["rig_bones_world"] = {
        b.name: {"head": [round(x, 6) for x in (rig.matrix_world @ b.head_local)],
                 "tail": [round(x, 6) for x in (rig.matrix_world @ b.tail_local)]}
        for b in rig.data.bones
    }

    # 3. 衣服（只收 CC0）
    licenses = pack_licenses(LocationService)
    worn = []
    for fname in opts["clothes"]:
        name = fname.replace(".mhclo", "")
        meta = licenses.get(name)
        path = AssetService.find_asset_absolute_path(fname, asset_subdir="clothes")
        entry = {"file": fname, "path": path, "pack": PACK_NAME if meta else None,
                 "license": (meta or {}).get("license"), "author": (meta or {}).get("author"),
                 "file_header_says_cc0": bool(path and file_has_cc0_header(path))}
        if not path or not meta or str(meta.get("license")).upper() != "CC0" or not entry["file_header_says_cc0"]:
            result["clothes"] = worn + [entry]
            result["passed"] = False
            C.write_json(out, result)
            raise SystemExit("衣服不是確認過的 CC0：%s" % entry)
        HumanService.add_mhclo_asset(path, basemesh, asset_type="Clothes", subdiv_levels=0, material_type="GAMEENGINE")
        worn.append(entry)
    result["clothes"] = worn

    # 4. 輸出用複本：烘焙遮罩、移除輔助幾何
    export_root = ExportService.create_character_copy(basemesh, name_suffix="_export")
    export_basemesh = ObjectService.find_object_of_type_amongst_nearest_relatives(export_root, "Basemesh")
    ExportService.bake_modifiers_remove_helpers(export_basemesh, bake_masks=True, bake_subdiv=True,
                                                remove_helpers=True, also_proxy=True)
    bpy.ops.object.mode_set(mode='OBJECT') if bpy.context.object and bpy.context.object.mode != 'OBJECT' else None

    bone_names = {b.name for b in export_root.data.bones}
    meshes = [c for c in ObjectService.get_list_of_children(export_root) if c.type == 'MESH']
    result["export_objects"] = [export_root.name] + [m.name for m in meshes]
    raw, after = {}, {}
    for m in meshes:
        raw[m.name] = bone_weight_stats(m, bone_names)
    for m in meshes:
        limit_and_normalize(m)
        after[m.name] = bone_weight_stats(m, bone_names)
        after[m.name]["triangles"] = tri_count(m)
        after[m.name]["modifiers"] = [md.type for md in m.modifiers]
        after[m.name]["shape_keys"] = len(m.data.shape_keys.key_blocks) if m.data.shape_keys else 0
        after[m.name]["is_body"] = (m == export_basemesh)
    result["weights_raw_before_limit"] = raw
    result["weights_after_limit_normalize"] = after
    result["mesh_world_bbox"] = {m.name: world_bbox(m) for m in meshes}
    result["body_mesh_name"] = export_basemesh.name

    # 5. FBX（只選輸出用的複本）
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    export_root.select_set(True)
    for child in ObjectService.get_list_of_children(export_root):
        child.select_set(True)
    bpy.context.view_layer.objects.active = export_root
    os.makedirs(os.path.dirname(opts["fbx"]), exist_ok=True)
    ret = bpy.ops.export_scene.fbx(filepath=opts["fbx"], **FBX_KWARGS)
    result["fbx_export_return"] = sorted(ret)
    result["fbx_kwargs"] = {k: (sorted(v) if isinstance(v, set) else v) for k, v in FBX_KWARGS.items()}
    result["fbx"] = os.path.abspath(opts["fbx"])
    result["fbx_exists"] = os.path.isfile(opts["fbx"])
    if result["fbx_exists"]:
        result["fbx_bytes"] = os.path.getsize(opts["fbx"])
        result["fbx_sha256"] = C.sha256_file(opts["fbx"])
    result["passed"] = bool(result["fbx_exists"] and not minors and result["rig_json_bone_count"] == 53)
    print("通過" if result["passed"] else "失敗", "：0.3 建置與輸出", result.get("fbx"))
    C.write_json(out, result)
    if not result["passed"]:
        raise SystemExit(1)


main()
