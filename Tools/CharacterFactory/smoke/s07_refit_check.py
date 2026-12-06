# -*- coding: utf-8 -*-
"""
第 0 步 0.7：MPFB 改體重、年齡之後，骨架會不會重新擬合？（Blender 背景模式執行）

用途：回答設計文件 §3.3 的問題——體型變化要用「同一副骨架、只改網格」還是「同名不同擬合」。
  每個情境都從基準人（28 歲、體重／肌肉／身高 0.5，女或男，加 game_engine 骨架）開始，量三種狀態：
    A. 只改 macro（HumanObjectProperties.set_value + TargetService.reapply_macro_details，
       就是 MPFB 介面在「Auto refit assets」關閉＝預設值時的做法）：骨頭有沒有動？身體網格動了多少？
    B. 再呼叫 HumanService.refit()（介面的「Refit assets to basemesh」按鈕）：骨頭移動多少？
    C. 直接用新的 macro 從頭建人加骨架：和 B 差多少？（B 沒有重新貼地，所以另外扣掉腳底高度差再比一次）
  數字單位：公分。只量數值，不算圖。

用法：
  blender.exe --background --python-exit-code 1 --python s07_refit_check.py -- [--out <json>]
  預設輸出：Tools/CharacterFactory/out/smoke/refit_check.json

不開視窗、不算圖、不截圖。
"""

import math
import os
import sys

sys.dont_write_bytecode = True  # 不在 smoke 資料夾留下 __pycache__（這個資料夾會進 git）
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_smoke_common as C  # noqa: E402

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

BASE = {"years": 28, "gender": 0.0, "weight": 0.5, "muscle": 0.5, "height": 0.5}
MACRO_KEYS = ("weight", "muscle", "height")   # 情境裡可以改的 macro（年齡用 years 另外換算）
# base_gender：基準人的性別（0 = 女、1 = 男）；沒寫就用 BASE。muscle、height 兩組是參考用（0.7 只問體重、年齡）。
SCENARIOS = [
    {"id": "F_weight_0.0", "label": "女：體重 0.5 -> 0.0（最瘦，極端值）", "weight": 0.0},
    {"id": "F_weight_0.2", "label": "女：體重 0.5 -> 0.2（偏瘦）", "weight": 0.2},
    {"id": "F_weight_0.8", "label": "女：體重 0.5 -> 0.8（偏胖）", "weight": 0.8},
    {"id": "F_weight_1.0", "label": "女：體重 0.5 -> 1.0（最胖，極端值）", "weight": 1.0},
    {"id": "F_age_45", "label": "女：年齡 28 -> 45 歲", "years": 45},
    {"id": "F_age_65", "label": "女：年齡 28 -> 65 歲", "years": 65},
    {"id": "F_weight_0.8_age_65", "label": "女：體重 0.8 + 65 歲", "weight": 0.8, "years": 65},
    {"id": "M_weight_0.0", "label": "男：體重 0.5 -> 0.0（最瘦，極端值）", "base_gender": 1.0, "weight": 0.0},
    {"id": "M_weight_1.0", "label": "男：體重 0.5 -> 1.0（最胖，極端值）", "base_gender": 1.0, "weight": 1.0},
    {"id": "M_age_45", "label": "男：年齡 28 -> 45 歲", "base_gender": 1.0, "years": 45},
    {"id": "F_muscle_0.0", "label": "參考：女：肌肉 0.5 -> 0.0", "muscle": 0.0},
    {"id": "F_muscle_1.0", "label": "參考：女：肌肉 0.5 -> 1.0", "muscle": 1.0},
    {"id": "F_height_1.0", "label": "參考：女：身高 0.5 -> 1.0", "height": 1.0},
]


def parse():
    args = C.script_args()
    out = os.path.join(C.SMOKE_OUT_DIR, "refit_check.json")
    i = 0
    while i < len(args):
        if args[i] == "--out":
            out = args[i + 1]
            i += 2
        else:
            raise SystemExit("不認得的參數：%s" % args[i])
    return out


def clear_scene():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)


def bones_world(rig):
    return {b.name: (tuple(rig.matrix_world @ b.head_local), tuple(rig.matrix_world @ b.tail_local)) for b in rig.data.bones}


def mesh_world_verts(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    me = ev.to_mesh()
    pts = [tuple(obj.matrix_world @ v.co) for v in me.vertices]
    ev.to_mesh_clear()
    return pts


def joint_helper_coords(obj):
    """MPFB 擬合骨架用的是 joint-* 頂點群組（關節方塊，輔助幾何）。用形狀鍵混合後的座標（含被遮罩的輔助幾何）。"""
    import numpy as np
    me = obj.data
    n = len(me.vertices)
    keys = me.shape_keys.key_blocks if me.shape_keys else []
    co = np.zeros(n * 3, dtype=np.float64)
    if keys:
        basis = np.zeros(n * 3)
        keys[0].data.foreach_get("co", basis)
        co[:] = basis
        for kb in keys[1:]:
            if kb.value == 0.0 or kb.mute:
                continue
            tmp = np.zeros(n * 3)
            kb.data.foreach_get("co", tmp)
            co += (tmp - basis) * kb.value
    else:
        me.vertices.foreach_get("co", co)
    co = co.reshape(n, 3)
    joint_groups = {vg.index for vg in obj.vertex_groups if vg.name.startswith("joint-")}
    out = {}
    for v in me.vertices:
        if any(g.group in joint_groups for g in v.groups):
            out[v.index] = tuple(obj.matrix_world @ Vector(co[v.index]))
    return out


def disp_stats(a, b):
    """兩組點的位移（公分）：最大、平均、最大的是哪一個。a、b 為 dict(name -> 點)。"""
    ds = {k: math.dist(a[k], b[k]) * 100.0 for k in a if k in b}
    if not ds:
        return {"max_cm": None, "mean_cm": None, "worst": None}
    worst = max(ds, key=ds.get)
    return {"max_cm": round(ds[worst], 4), "mean_cm": round(sum(ds.values()) / len(ds), 4), "worst": worst}


def bone_heads(b):
    return {k: v[0] for k, v in b.items()}


def bone_lengths(b):
    return {k: math.dist(v[0], v[1]) for k, v in b.items()}


def top_moves(a, b, n=6):
    ds = sorted(((math.dist(a[k], b[k]) * 100.0, k) for k in a if k in b), reverse=True)[:n]
    return [{"bone": k, "cm": round(d, 3)} for d, k in ds]


def build(S, macro):
    basemesh = S["HumanService"].create_human(macro_detail_dict=macro)
    rig = S["HumanService"].add_builtin_rig(basemesh, "game_engine")
    return basemesh, rig


def main():
    out = parse()
    C.remove_if_exists(out)
    S = C.mpfb_services()
    TargetService, HumanService = S["TargetService"], S["HumanService"]
    HOP = C.mpfb_human_object_properties()
    result = {"step": "0.7", "blender": C.blender_info(), "baseline": BASE, "scenarios": []}

    all_ok = True
    for sc in SCENARIOS:
        clear_scene()
        gender = float(sc.get("base_gender", BASE["gender"]))
        base_macro = C.default_macro(TargetService, years=BASE["years"], gender=gender, weight=BASE["weight"],
                                     height=BASE["height"], muscle=BASE["muscle"])
        basemesh, rig = build(S, base_macro)
        b0 = bones_world(rig)
        m0 = mesh_world_verts(basemesh)
        j0 = joint_helper_coords(basemesh)
        lowest0 = min(p[2] for p in m0)

        # A. 只改 macro（不 refit）
        changes = {}
        for key in MACRO_KEYS:
            if key in sc:
                changes[key] = float(sc[key])
        if "years" in sc:
            changes["age"] = C.adult_age_value(sc["years"])
        for key, value in changes.items():
            HOP.set_value(key, value, entity_reference=basemesh)
        TargetService.reapply_macro_details(basemesh)
        minors = C.minor_macro_targets(basemesh, TargetService)
        targets_after = C.macro_target_values(basemesh, TargetService)
        b1 = bones_world(rig)
        m1 = mesh_world_verts(basemesh)
        j1 = joint_helper_coords(basemesh)
        body = {i: p for i, p in enumerate(m1)}
        body0 = {i: p for i, p in enumerate(m0)}
        lowest1 = min(p[2] for p in m1)

        # B. refit
        HumanService.refit(basemesh)
        b2 = bones_world(rig)

        # C. 從頭建
        clear_scene()
        new_macro = C.default_macro(TargetService, years=sc.get("years", BASE["years"]), gender=gender,
                                    weight=sc.get("weight", BASE["weight"]), height=sc.get("height", BASE["height"]),
                                    muscle=sc.get("muscle", BASE["muscle"]))
        basemesh3, rig3 = build(S, new_macro)
        b3 = bones_world(rig3)
        minors3 = C.minor_macro_targets(basemesh3, TargetService)

        # B 沒有重新貼地：把 B 的骨頭往下移 lowest1（變更後腳底的高度）再和 C 比
        b2_grounded = {k: ((h[0], h[1], h[2] - lowest1), (t[0], t[1], t[2] - lowest1)) for k, (h, t) in b2.items()}
        len0, len2 = bone_lengths(b0), bone_lengths(b2)
        len_change = sorted(((abs(len2[k] - len0[k]) * 100.0, k) for k in len0), reverse=True)[:5]

        entry = {
            "id": sc["id"],
            "label": sc["label"],
            "base_gender": gender,
            "macro_changes": changes,
            "macro_targets_after_change": targets_after,
            "minor_macro_targets": minors + minors3,
            "body_mesh_change": dict(disp_stats(body0, body), vertices=len(m1)),
            "joint_helper_change": dict(disp_stats(j0, j1), vertices=len(j1)),
            "feet_lowest_z_cm": {"baseline": round(lowest0 * 100, 4), "after_macro_change": round(lowest1 * 100, 4)},
            "A_macro_only_bone_move": disp_stats(bone_heads(b0), bone_heads(b1)),
            "B_after_refit_bone_move": disp_stats(bone_heads(b0), bone_heads(b2)),
            "B_top_moved_bones": top_moves(bone_heads(b0), bone_heads(b2)),
            "B_bone_length_change_top_cm": [{"bone": k, "cm": round(d, 3)} for d, k in len_change],
            "B_vs_C_fresh_build_raw": disp_stats(bone_heads(b2), bone_heads(b3)),
            "B_grounded_vs_C_fresh_build": disp_stats(bone_heads(b2_grounded), bone_heads(b3)),
            "bone_count_after_refit": len(b2),
            "bone_names_unchanged": set(b0) == set(b2) == set(b3),
        }
        entry["auto_refit_happened"] = (entry["A_macro_only_bone_move"]["max_cm"] or 0.0) > 1e-4
        entry["refit_moves_bones"] = (entry["B_after_refit_bone_move"]["max_cm"] or 0.0) > 1e-3
        entry["refit_matches_fresh_build_cm"] = entry["B_grounded_vs_C_fresh_build"]["max_cm"]
        all_ok = all_ok and not entry["minor_macro_targets"] and entry["bone_names_unchanged"] and len(b2) == 53
        result["scenarios"].append(entry)
        print(sc["id"], "身體最大位移", entry["body_mesh_change"]["max_cm"], "cm；只改 macro 骨頭最大位移",
              entry["A_macro_only_bone_move"]["max_cm"], "cm；refit 後", entry["B_after_refit_bone_move"]["max_cm"],
              "cm；refit 和重建差", entry["refit_matches_fresh_build_cm"], "cm")

    sc_list = result["scenarios"]

    def max_move(pred):
        vals = [s["B_after_refit_bone_move"]["max_cm"] for s in sc_list if pred(s)]
        return max(vals) if vals else None

    def only(key):
        return lambda s: set(s["macro_changes"]) == {key}

    result["summary"] = {
        "auto_refit_on_macro_change": any(s["auto_refit_happened"] for s in sc_list),
        "weight_only_max_bone_move_after_refit_cm": max_move(only("weight")),
        "weight_only_genders_tested": sorted({s["base_gender"] for s in sc_list if only("weight")(s)}),
        "age_scenarios_max_bone_move_after_refit_cm": max_move(lambda s: "age" in s["macro_changes"]),
        "muscle_only_max_bone_move_after_refit_cm": max_move(only("muscle")),
        "height_only_max_bone_move_after_refit_cm": max_move(only("height")),
        "max_refit_vs_fresh_build_cm": max(s["refit_matches_fresh_build_cm"] for s in sc_list),
        "note": "A=只改 macro（MPFB 預設不自動 refit）；B=呼叫 HumanService.refit()；C=用新 macro 從頭建。"
                "骨頭名稱和數量在三種狀態都相同。性別 0 = 女、1 = 男。",
    }
    result["passed"] = bool(all_ok)
    print("通過" if result["passed"] else "失敗", "：0.7 refit 檢查", result["summary"])
    C.write_json(out, result)
    if not result["passed"]:
        raise SystemExit(1)


main()
