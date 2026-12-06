# -*- coding: utf-8 -*-
"""
第 0 步 0.4：MPFB 的年齡換算和 MakeHuman human.py 比對（Blender 背景模式執行）。

用途：
  - MPFB 沒有「歲數」的函式（原始碼裡找不到 year）；它只有 age 滑桿值 0–1，
    由 data/targets/macrodetails/macro.json 的 age 區段把滑桿值內插成 baby／child／young／old 四個形狀鍵的權重
    （TargetService._interpolate_macro_components）。
  - MakeHuman apps/human.py：getAgeYears()／setAgeYears() 定義 1 歲 = 0、25 歲 = 0.5、90 歲 = 1.0；
    _setAgeVals() 定義四個權重（baby 0、child 0.1875、young 0.5、old 1.0）。
  - 這個腳本：
      1. 讀 macro.json 的 age 區段，確認錨點（0.1875、0.5）。
      2. 在一串滑桿值上，比較 MPFB 的權重和 MakeHuman 的權重，算出最大差異。
      3. 確認滑桿值 >= 0.5 時，MPFB 不會產生 baby、child 權重。
      4. 用 25、28、45、65 歲實際建人（create_human，明確傳 macro_detail_dict），
         檢查載入的形狀鍵沒有 baby、child。
      5. 記錄 RandomizationService 的年齡錨點（有 baby、child，禁止使用預設值）。

用法：
  blender.exe --background --python-exit-code 1 --python s04_age_mapping.py -- [--out <json>]
  預設輸出：Tools/CharacterFactory/out/smoke/age_mapping.json

不開視窗、不算圖、不截圖。
"""

import json
import os
import sys

sys.dont_write_bytecode = True  # 不在 smoke 資料夾留下 __pycache__（這個資料夾會進 git）
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_smoke_common as C  # noqa: E402

import bpy  # noqa: E402

SAMPLE_VALUES = [0.0, 0.1, 0.1875, 0.3, 0.45, 0.5, 0.5231, 0.55, 0.6, 0.6538, 0.7, 0.75, 0.8, 0.85, 0.9, 0.95, 1.0]
BUILD_YEARS = [25, 28, 45, 65]
TABLE_YEARS = [25, 28, 30, 35, 40, 45, 50, 55, 60, 65, 90]


def parse():
    args = C.script_args()
    out = os.path.join(C.SMOKE_OUT_DIR, "age_mapping.json")
    i = 0
    while i < len(args):
        if args[i] == "--out":
            out = args[i + 1]
            i += 2
        else:
            raise SystemExit("不認得的參數：%s" % args[i])
    return out


def mpfb_age_weights(TargetService, value):
    comps = TargetService._interpolate_macro_components("age", value)
    w = {"baby": 0.0, "child": 0.0, "young": 0.0, "old": 0.0}
    for name, weight in comps:
        w[name] = w.get(name, 0.0) + float(weight)
    return w


def main():
    out = parse()
    C.remove_if_exists(out)
    result = {"step": "0.4", "blender": C.blender_info()}
    S = C.mpfb_services()
    TargetService, HumanService, LocationService = S["TargetService"], S["HumanService"], S["LocationService"]

    macro_json = os.path.join(LocationService.get_mpfb_data("targets"), "macrodetails", "macro.json")
    with open(macro_json, "r", encoding="utf-8") as f:
        age_parts = json.load(f)["macrotargets"]["age"]["parts"]
    result["mpfb_macro_json"] = macro_json
    result["mpfb_age_parts"] = age_parts

    # 1. 錨點
    boundaries = sorted({round(p["lowest"], 4) for p in age_parts} | {round(p["highest"], 4) for p in age_parts})
    result["mpfb_age_part_boundaries"] = boundaries
    anchors_ok = (
        any(p["low"] == "child" and p["high"] == "young" and abs(p["lowest"] - 0.1875) < 1e-3 and abs(p["highest"] - 0.5) < 1e-3 for p in age_parts)
        and any(p["low"] == "young" and p["high"] == "old" and abs(p["lowest"] - 0.5) < 1e-3 for p in age_parts)
    )
    result["check_anchors_same_as_makehuman"] = anchors_ok

    # 2. 逐點比對
    rows = []
    max_delta = 0.0
    for v in SAMPLE_VALUES:
        mp = mpfb_age_weights(TargetService, v)
        mh = C.mh_age_weights(v)
        delta = max(abs(mp[k] - mh[k]) for k in ("baby", "child", "young", "old"))
        max_delta = max(max_delta, delta)
        rows.append({"value": v, "years_makehuman": round(C.age_value_to_years(v), 2),
                     "mpfb": {k: round(x, 4) for k, x in mp.items()},
                     "makehuman": {k: round(x, 4) for k, x in mh.items()},
                     "max_abs_delta": round(delta, 4)})
    result["comparison"] = rows
    result["max_abs_delta_all"] = round(max_delta, 4)
    adult_rows = [r for r in rows if r["value"] >= 0.5]
    result["max_abs_delta_adult_range"] = round(max(r["max_abs_delta"] for r in adult_rows), 4)
    result["check_no_minor_weights_at_or_above_0_5"] = all(
        r["mpfb"]["baby"] == 0.0 and r["mpfb"]["child"] == 0.0 for r in adult_rows)

    # 歲數 -> 滑桿值（MakeHuman setAgeYears）
    result["years_to_value"] = [{"years": y, "value": round(C.years_to_age_value(y), 6)} for y in TABLE_YEARS]

    # 3. 實際建人
    built = []
    for y in BUILD_YEARS:
        for obj in list(bpy.data.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        macro = C.default_macro(TargetService, years=y, gender=0.0)
        basemesh = HumanService.create_human(macro_detail_dict=macro)
        built.append({"years": y, "age_value": round(macro["age"], 6),
                      "minor_macro_targets": C.minor_macro_targets(basemesh, TargetService),
                      "macro_targets": C.macro_target_values(basemesh, TargetService)})
    result["built_humans"] = built
    result["check_built_humans_have_no_minor_targets"] = all(not b["minor_macro_targets"] for b in built)

    # 4. 隨機功能的年齡錨點（記錄用；專案禁止用預設值）
    try:
        age_values = C.dynamic_import("mpfb.services.randomizationservice", "_AGE_VALUES")
        result["randomization_age_anchors"] = dict(age_values)
    except Exception as exc:  # 只記錄
        result["randomization_age_anchors_error"] = repr(exc)

    # 5. 護欄函式自我檢查
    try:
        C.adult_age_value(24.9)
        result["check_guard_rejects_under_25"] = False
    except ValueError:
        result["check_guard_rejects_under_25"] = True
    result["check_25_years_is_0_5"] = abs(C.years_to_age_value(25) - 0.5) < 1e-12

    result["conclusion"] = (
        "錨點相同（child 0.1875、young 0.5、old 1.0）；MPFB 沒有歲數換算，歲數用 MakeHuman getAgeYears/setAgeYears："
        "0.5 = 25 歲、1.0 = 90 歲，25 歲以上 = 0.5 + (歲數 - 25) / 130。"
        "MPFB 的 macro.json 區間端點是 -0.01 與 1.01，所以同一個滑桿值的權重和 MakeHuman 略有差異（見 max_abs_delta）。"
    )
    result["passed"] = bool(
        anchors_ok and result["check_no_minor_weights_at_or_above_0_5"]
        and result["check_built_humans_have_no_minor_targets"] and result["check_guard_rejects_under_25"]
        and result["check_25_years_is_0_5"]
    )
    print("通過" if result["passed"] else "失敗", "：0.4 年齡換算；成年範圍最大權重差", result["max_abs_delta_adult_range"])
    C.write_json(out, result)
    if not result["passed"]:
        raise SystemExit(1)


main()
