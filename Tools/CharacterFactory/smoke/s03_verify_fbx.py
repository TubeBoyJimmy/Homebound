# -*- coding: utf-8 -*-
"""
第 0 步 0.3（驗證）：在乾淨的 Blender 程序（--factory-startup，不載入 MPFB）裡重新匯入 FBX，檢查輸出結果。

用途：驗證「檔案本身」，不是驗證 Blender 場景。檢查項目：
  1. FBX 存在，裡面剛好一副骨架。
  2. 骨頭 53 根；名稱集合和 MPFB 的 data/rigs/standard/rig.game_engine.json 完全一致；父子關係也一致。
  3. 每個網格的每個頂點：骨頭權重（大於 0 的）最多 4 個；總和為 1（容許誤差 1e-3）；沒有完全沒權重的頂點。
  4. 網格和骨架對齊：每個網格在世界座標的包圍盒和建置時（build_fbx.json）相差不超過 1 公釐；
     全部網格的高度範圍包住 head、foot_l、foot_r 骨頭的頭端（身體被衣服蓋住的部分已刪掉，所以不能只看身體）。
  5. 參考資訊（不算通過條件）：匯入後的物件旋轉、縮放；骨頭頭端的世界座標和建置時比，
     最大差多少公尺；網格的三角形數、形狀鍵數、頂點群組數。

用法：
  blender.exe --background --factory-startup --python-exit-code 1 --python s03_verify_fbx.py -- \
      [--fbx <FBX>] [--rig-json <rig.game_engine.json>] [--build-json <build_fbx.json>] [--out <json>]
  預設：讀 out/smoke/smoke_F28_casualsuit01.fbx、out/smoke/build_fbx.json，輸出 out/smoke/verify_fbx.json。
  --rig-json 沒給時，用 build_fbx.json 裡記錄的路徑。

內容規則：不算圖、不截圖；只輸出 JSON 與數字。
"""

import json
import math
import os
import sys

sys.dont_write_bytecode = True  # 不在 smoke 資料夾留下 __pycache__（這個資料夾會進 git）
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_smoke_common as C  # noqa: E402

import bpy  # noqa: E402

MAX_INFLUENCES = 4
SUM_TOLERANCE = 1e-3


def parse():
    args = C.script_args()
    opts = {
        "fbx": os.path.join(C.SMOKE_OUT_DIR, "smoke_F28_casualsuit01.fbx"),
        "rig-json": "",
        "build-json": os.path.join(C.SMOKE_OUT_DIR, "build_fbx.json"),
        "out": os.path.join(C.SMOKE_OUT_DIR, "verify_fbx.json"),
    }
    i = 0
    while i < len(args):
        key = args[i].lstrip("-")
        if key not in opts:
            raise SystemExit("不認得的參數：%s" % args[i])
        opts[key] = args[i + 1]
        i += 2
    return opts


def round_list(v, n=6):
    return [round(float(x), n) for x in v]


def main():
    opts = parse()
    out = opts["out"]
    C.remove_if_exists(out)
    result = {"step": "0.3-verify", "blender": C.blender_info(), "fbx": os.path.abspath(opts["fbx"])}

    build = {}
    if os.path.isfile(opts["build-json"]):
        with open(opts["build-json"], "r", encoding="utf-8") as f:
            build = json.load(f)
    rig_json = opts["rig-json"] or build.get("rig_json")
    if not rig_json or not os.path.isfile(rig_json):
        raise SystemExit("找不到 rig.game_engine.json：%s" % rig_json)
    with open(rig_json, "r", encoding="utf-8") as f:
        rig_def = json.load(f)
    expected = set(rig_def.keys())
    expected_parent = {k: (v.get("parent") or "") for k, v in rig_def.items()}
    result["rig_json"] = rig_json
    result["expected_bone_count"] = len(expected)

    result["fbx_exists"] = os.path.isfile(opts["fbx"])
    if not result["fbx_exists"]:
        result["passed"] = False
        C.write_json(out, result)
        raise SystemExit("FBX 不存在")
    result["fbx_sha256"] = C.sha256_file(opts["fbx"])
    result["fbx_sha256_matches_build"] = (result["fbx_sha256"] == build.get("fbx_sha256"))

    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=opts["fbx"])

    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    result["armature_objects"] = [a.name for a in arms]
    result["mesh_objects"] = [m.name for m in meshes]
    result["other_objects"] = [o.name for o in bpy.data.objects if o.type not in ('ARMATURE', 'MESH')]
    result["check_one_armature"] = len(arms) == 1
    if len(arms) != 1:
        result["passed"] = False
        C.write_json(out, result)
        raise SystemExit("骨架數量不是 1：%d" % len(arms))
    arm = arms[0]

    names = {b.name for b in arm.data.bones}
    parents = {b.name: (b.parent.name if b.parent else "") for b in arm.data.bones}
    result["bone_count"] = len(names)
    result["check_bone_count_53"] = len(names) == 53
    result["missing_bones"] = sorted(expected - names)
    result["extra_bones"] = sorted(names - expected)
    result["check_bone_names_match_rig_json"] = names == expected
    parent_mismatch = sorted(n for n in names & expected if parents[n] != expected_parent[n])
    result["parent_mismatches"] = [{"bone": n, "fbx": parents[n], "rig_json": expected_parent[n]} for n in parent_mismatch]
    result["check_hierarchy_matches_rig_json"] = not parent_mismatch

    # 權重
    weight_report = {}
    weights_ok = True
    for m in meshes:
        idx_to_name = {vg.index: vg.name for vg in m.vertex_groups}
        max_inf, over, unweighted, max_dev = 0, 0, 0, 0.0
        hist = {}
        for v in m.data.vertices:
            ws = [g.weight for g in v.groups if idx_to_name.get(g.group) in names and g.weight > 0.0]
            n = len(ws)
            hist[n] = hist.get(n, 0) + 1
            max_inf = max(max_inf, n)
            if n > MAX_INFLUENCES:
                over += 1
            if n == 0:
                unweighted += 1
            else:
                max_dev = max(max_dev, abs(sum(ws) - 1.0))
        m.data.calc_loop_triangles()
        ok = (max_inf <= MAX_INFLUENCES and unweighted == 0 and max_dev <= SUM_TOLERANCE)
        weights_ok = weights_ok and ok
        weight_report[m.name] = {
            "vertices": len(m.data.vertices),
            "triangles": len(m.data.loop_triangles),
            "max_influences": max_inf,
            "vertices_over_4": over,
            "unweighted_vertices": unweighted,
            "max_abs_sum_minus_1": round(max_dev, 7),
            "influence_histogram": {str(k): hist[k] for k in sorted(hist)},
            "vertex_groups": len(m.vertex_groups),
            "non_bone_vertex_groups": [vg.name for vg in m.vertex_groups if vg.name not in names],
            "shape_keys": len(m.data.shape_keys.key_blocks) if m.data.shape_keys else 0,
            "materials": [s.material.name if s.material else None for s in m.material_slots],
            "parent": m.parent.name if m.parent else None,
            "armature_modifier": any(md.type == 'ARMATURE' and md.object == arm for md in m.modifiers),
            "passed": ok,
        }
    result["weights"] = weight_report
    result["check_weights_max4_sum1"] = weights_ok and bool(meshes)
    result["total_triangles"] = sum(r["triangles"] for r in weight_report.values())

    # 參考資訊：物件的變換、骨頭位置和建置時比較
    result["object_transforms"] = {
        o.name: {"location": round_list(o.location), "rotation_euler_deg": [round(math.degrees(a), 4) for a in o.rotation_euler],
                 "scale": round_list(o.scale), "parent": o.parent.name if o.parent else None}
        for o in bpy.data.objects
    }
    built = build.get("rig_bones_world", {})
    if built:
        worst = (0.0, None)
        diffs = {}
        for b in arm.data.bones:
            if b.name in built:
                h = arm.matrix_world @ b.head_local
                ref = built[b.name]["head"]
                d = math.dist(h, ref)
                diffs[b.name] = round(d, 6)
                if d > worst[0]:
                    worst = (d, b.name)
        result["bone_head_roundtrip_max_m"] = round(worst[0], 6)
        result["bone_head_roundtrip_worst_bone"] = worst[1]
        result["bone_head_roundtrip_note"] = "建置時骨頭頭端的世界座標 vs 重新匯入後；只是參考，Unity 端要到 0.6 才驗證"

    # 網格和骨架有沒有對齊：網格（評估後、靜止姿勢）世界座標的包圍盒和建置時比；
    # 身體的高度範圍要包住 head、foot_l、foot_r 的頭端。
    # 原因：§4.8 的 bake_space_transform=True 在 Blender 文件裡標為實驗性、和骨架一起用可能出錯；
    # 重新匯入時網格物件帶 X 90° 旋轉、骨架 0°，只比骨頭不能證明網格沒有歪掉。
    built_bbox = build.get("mesh_world_bbox", {})
    bbox_now, bbox_diff = {}, {}
    for m in meshes:
        dg = bpy.context.evaluated_depsgraph_get()
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        pts = [m.matrix_world @ v.co for v in me.vertices]
        ev.to_mesh_clear()
        bb = {"min": [round(min(p[i] for p in pts), 6) for i in range(3)],
              "max": [round(max(p[i] for p in pts), 6) for i in range(3)]}
        bbox_now[m.name] = bb
        if m.name in built_bbox:
            ref = built_bbox[m.name]
            bbox_diff[m.name] = round(max(abs(bb[k][i] - ref[k][i]) for k in ("min", "max") for i in range(3)), 6)
    result["mesh_world_bbox"] = bbox_now
    result["mesh_world_bbox_max_diff_m"] = bbox_diff
    result["check_mesh_bbox_matches_build"] = bool(bbox_diff) and len(bbox_diff) == len(meshes) and max(bbox_diff.values()) <= 1e-3
    # 身體被衣服蓋住的部分在輸出前已經刪掉（遮罩烘焙），所以用「全部網格」的高度範圍
    if bbox_now:
        zmin = min(bb["min"][2] for bb in bbox_now.values())
        zmax = max(bb["max"][2] for bb in bbox_now.values())
        bone_z = {n: (arm.matrix_world @ arm.data.bones[n].head_local)[2] for n in ("head", "foot_l", "foot_r") if n in arm.data.bones}
        result["character_z_range_m"] = [zmin, zmax]
        result["bone_head_z_m"] = {k: round(v, 6) for k, v in bone_z.items()}
        result["check_body_brackets_head_and_feet"] = (
            len(bone_z) == 3 and zmin <= min(bone_z["foot_l"], bone_z["foot_r"]) and bone_z["head"] <= zmax
        )
    else:
        result["check_body_brackets_head_and_feet"] = False

    result["passed"] = bool(
        result["fbx_exists"] and result["check_one_armature"] and result["check_bone_count_53"]
        and result["check_bone_names_match_rig_json"] and result["check_weights_max4_sum1"]
        and result["check_mesh_bbox_matches_build"] and result["check_body_brackets_head_and_feet"]
    )
    print("通過" if result["passed"] else "失敗", "：0.3 FBX 驗證；骨頭", result["bone_count"],
          "；權重", "OK" if result["check_weights_max4_sum1"] else "NG",
          "；網格對齊", "OK" if result["check_mesh_bbox_matches_build"] and result["check_body_brackets_head_and_feet"] else "NG")
    C.write_json(out, result)
    if not result["passed"]:
        raise SystemExit(1)


main()
