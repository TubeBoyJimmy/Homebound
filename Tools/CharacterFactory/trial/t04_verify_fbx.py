# -*- coding: utf-8 -*-
"""
第 1 步 A 案試作：在乾淨的 Blender 程序（--factory-startup，不載入 MPFB）重新匯入試作的 FBX，檢查「檔案本身」。

檢查項目（全部通過才算過）：
  1. 一副骨架、骨頭 53 根，名稱和父子關係和 MPFB 的 rig.game_engine.json 一致。
  2. 一個網格、3 個材質槽（HB_Mat_Passenger_Skin、_Cloth、_Hair 的順序）、沒有形狀鍵。
  3. 每個頂點：骨頭權重最多 4 個、總和 1（誤差 1e-3）、沒有完全沒權重的頂點。
  4. 三角形數 <= 14,000（§3.10 的上限，含頭髮），和 build.json 記錄的一致。
  5. 腳底貼地：網格最低點的高度在 ±2 mm 內。
  6. 面向（Blender 座標，輸出前轉了 180 度）：左腳尖（ball_l 的尾端）在腳跟前方 → +Y；左手在 -X。
用法：
  blender.exe --background --factory-startup --python-exit-code 1 --python t04_verify_fbx.py -- --who F|M
結果：Tools/CharacterFactory/out/trial/<id>.verify.json
不算圖、不截圖。
"""

import json
import os
import sys

sys.dont_write_bytecode = True
TRIAL_DIR = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(os.path.dirname(TRIAL_DIR), "smoke"))
import cf_smoke_common as C  # noqa: E402

import bpy  # noqa: E402

FACTORY_DIR = os.path.dirname(TRIAL_DIR)
REPO_DIR = os.path.dirname(os.path.dirname(FACTORY_DIR))
OUT_TRIAL_DIR = os.path.join(FACTORY_DIR, "out", "trial")
UNITY_TRIAL_DIR = os.path.join(REPO_DIR, "Homebound", "Assets", "Homebound", "Characters", "Passengers", "Trial")
RIG_JSON = "E:/Dev/Tools/blender-5.2/portable/extensions/user_default/mpfb/data/rigs/standard/rig.game_engine.json"
MAX_TRIS = 14000
MATERIALS = ["HB_Mat_Passenger_Skin", "HB_Mat_Passenger_Cloth", "HB_Mat_Passenger_Hair"]


def parse():
    args = C.script_args()
    opts = {"who": "F"}
    i = 0
    while i < len(args):
        k = args[i].lstrip("-")
        if k not in opts:
            raise SystemExit("不認得的參數：%s" % args[i])
        opts[k] = args[i + 1]
        i += 2
    return opts


def check_one(path, build_tris, rig_def):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=path)
    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    r = {"fbx": path, "sha256": C.sha256_file(path), "armatures": [a.name for a in arms], "meshes": [m.name for m in meshes]}
    ok = len(arms) == 1 and len(meshes) == 1
    if not ok:
        r["passed"] = False
        return r
    arm, me = arms[0], meshes[0]
    names = {b.name for b in arm.data.bones}
    parents = {b.name: (b.parent.name if b.parent else "") for b in arm.data.bones}
    expected = set(rig_def)
    r["bones"] = len(names)
    r["bone_names_match"] = names == expected
    r["parent_mismatch"] = sorted(n for n in names & expected if parents[n] != (rig_def[n].get("parent") or ""))
    mats = [s.material.name.split(".")[0] if s.material else None for s in me.material_slots]
    r["materials"] = mats
    r["materials_ok"] = mats == MATERIALS
    r["shape_keys"] = len(me.data.shape_keys.key_blocks) if me.data.shape_keys else 0
    idx = {vg.index: vg.name for vg in me.vertex_groups}
    max_inf = unweighted = 0
    max_dev = 0.0
    for v in me.data.vertices:
        ws = [g.weight for g in v.groups if idx.get(g.group) in names and g.weight > 0.0]
        max_inf = max(max_inf, len(ws))
        if not ws:
            unweighted += 1
        else:
            max_dev = max(max_dev, abs(sum(ws) - 1.0))
    r["weights"] = {"max_influences": max_inf, "unweighted_vertices": unweighted, "max_abs_sum_minus_1": round(max_dev, 7)}
    me.data.calc_loop_triangles()
    r["triangles"] = len(me.data.loop_triangles)
    r["triangles_match_build"] = r["triangles"] == build_tris
    zs = [(me.matrix_world @ v.co).z for v in me.data.vertices]
    r["min_z_m"] = round(min(zs), 5)
    r["height_m"] = round(max(zs) - min(zs), 4)
    foot = arm.matrix_world @ arm.data.bones["foot_l"].head_local
    toe = arm.matrix_world @ arm.data.bones["ball_l"].tail_local
    hand = arm.matrix_world @ arm.data.bones["hand_l"].head_local
    r["facing_check"] = {"toe_minus_foot_y": round(toe.y - foot.y, 4), "hand_l_x": round(hand.x, 4)}
    r["passed"] = bool(r["bones"] == 53 and r["bone_names_match"] and not r["parent_mismatch"] and r["materials_ok"]
                       and r["shape_keys"] == 0 and max_inf <= 4 and unweighted == 0 and max_dev <= 1e-3
                       and r["triangles"] <= MAX_TRIS and r["triangles_match_build"] and abs(r["min_z_m"]) <= 0.002
                       and r["facing_check"]["toe_minus_foot_y"] > 0 and r["facing_check"]["hand_l_x"] < 0)
    return r


def main():
    opts = parse()
    pid = "HB_Trial_" + opts["who"]
    with open(os.path.join(OUT_TRIAL_DIR, pid + ".build.json"), "r", encoding="utf-8") as f:
        build = json.load(f)
    with open(RIG_JSON, "r", encoding="utf-8") as f:
        rig_def = json.load(f)
    out = {"step": "1-trial-verify", "blender": C.blender_info(), "id": pid, "results": {}}
    for variant in ("Paint", "Eyes"):
        path = os.path.join(UNITY_TRIAL_DIR, "%s_%s.fbx" % (pid, variant))
        out["results"][variant] = check_one(path, build["variants"][variant]["triangles"]["total"], rig_def)
    out["passed"] = all(v["passed"] for v in out["results"].values())
    C.write_json(os.path.join(OUT_TRIAL_DIR, pid + ".verify.json"), out)
    print("通過" if out["passed"] else "失敗", pid, {k: (v["triangles"], v["passed"]) for k, v in out["results"].items()})
    if not out["passed"]:
        raise SystemExit(1)


main()
