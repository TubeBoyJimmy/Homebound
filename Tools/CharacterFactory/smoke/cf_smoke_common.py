# -*- coding: utf-8 -*-
"""
Homebound 乘客角色工廠：第 0 步冒煙測試的共用函式（在 Blender 裡執行）。

用途：
  - 取得 MPFB 的服務類別（照 MPFB 範例腳本的 dynamic_import 做法）。
  - 年齡換算：歲數 <-> MakeHuman／MPFB 的 age 滑桿值。
    依據 MakeHuman `makehuman/apps/human.py` 的 getAgeYears()／setAgeYears()：
    MIN_AGE = 1、MID_AGE = 25、MAX_AGE = 90；0.5 = 25 歲、1.0 = 90 歲。
    （同檔 setAge() 的說明文字寫「1 是 70 歲、歲數 / 70」，是過時的註解，不採用。）
  - 成年護欄（內容規則 R1、R3）：乘客一律 25 歲以上，滑桿值一定 >= 0.5，
    而且 MPFB 實際載入的 macro 形狀鍵不能有 baby、child。
  - 讀取命令列 `--` 後面的參數、寫出結果 JSON、算 SHA256。

用法：
  smoke 資料夾裡的 Blender 腳本開頭先把本資料夾加進 sys.path，再
  `import cf_smoke_common as C`。本檔不單獨執行。

注意：
  - 只在 Blender 背景模式（--background）使用，不開視窗、不算圖、不截圖。
  - 不使用 MPFB 的 RandomizationService 和「New human」的年齡預設（裡面有 baby、child）。
  - 授權：dynamic_import() 照 MPFB 範例腳本（script_samples/*.py）的寫法改寫，MPFB 程式碼是
    GPL-3.0-or-later；本資料夾的腳本只當內部工具用，不隨遊戲發佈。要對外發佈時，視為 GPL-3.0-or-later。
"""

import hashlib
import importlib
import json
import os
import sys
import time

# ---------------------------------------------------------------------------
# 路徑常數（可以用命令列參數覆蓋）
# ---------------------------------------------------------------------------
SMOKE_DIR = os.path.dirname(os.path.abspath(__file__))
FACTORY_DIR = os.path.dirname(SMOKE_DIR)
OUT_DIR = os.path.join(FACTORY_DIR, "out")
SMOKE_OUT_DIR = os.path.join(OUT_DIR, "smoke")

# ---------------------------------------------------------------------------
# 年齡換算（MakeHuman apps/human.py）
# ---------------------------------------------------------------------------
MH_MIN_AGE = 1.0
MH_MID_AGE = 25.0
MH_MAX_AGE = 90.0
ADULT_MIN_YEARS = 25.0          # 專案規則：乘客 25 歲以上（R1 門檻 20 歲，再留 5 歲緩衝）
ADULT_MIN_AGE_VALUE = 0.5       # 25 歲對應的滑桿值


def years_to_age_value(years):
    """歲數 -> 滑桿值，照 MakeHuman setAgeYears()。"""
    years = float(years)
    if years < MH_MIN_AGE or years > MH_MAX_AGE:
        raise ValueError("歲數要在 %s 到 %s 之間：%s" % (MH_MIN_AGE, MH_MAX_AGE, years))
    if years < MH_MID_AGE:
        return (years - MH_MIN_AGE) / ((MH_MID_AGE - MH_MIN_AGE) * 2)
    return (years - MH_MID_AGE) / ((MH_MAX_AGE - MH_MID_AGE) * 2) + 0.5


def age_value_to_years(value):
    """滑桿值 -> 歲數，照 MakeHuman getAgeYears()。"""
    value = float(value)
    if value < 0.5:
        return MH_MIN_AGE + ((MH_MID_AGE - MH_MIN_AGE) * 2) * value
    return MH_MID_AGE + ((MH_MAX_AGE - MH_MID_AGE) * 2) * (value - 0.5)


def adult_age_value(years):
    """成年護欄：只接受 25 歲以上，回傳的滑桿值一定 >= 0.5。"""
    if float(years) < ADULT_MIN_YEARS:
        raise ValueError("內容規則：乘客必須 %s 歲以上，收到 %s" % (ADULT_MIN_YEARS, years))
    value = years_to_age_value(years)
    assert value >= ADULT_MIN_AGE_VALUE, "滑桿值 %s < 0.5" % value
    return value


def mh_age_weights(value):
    """MakeHuman _setAgeVals() 的 baby/child/young/old 權重（拿來和 MPFB 比對）。"""
    v = min(max(float(value), 0.0), 1.0)
    if v < 0.5:
        old = 0.0
        baby = max(0.0, 1 - v * 5.333)
        young = max(0.0, (v - 0.1875) * 3.2)
        child = max(0.0, min(1.0, 5.333 * v) - young)
    else:
        child = 0.0
        baby = 0.0
        old = max(0.0, v * 2 - 1)
        young = 1 - old
    return {"baby": baby, "child": child, "young": young, "old": old}


# ---------------------------------------------------------------------------
# MPFB 服務（MPFB 範例腳本的 dynamic_import）
# ---------------------------------------------------------------------------
def dynamic_import(absolute_package_str, key):
    """Blender 擴充的模組名稱是 bl_ext.<repo>.mpfb...，寫腳本時不知道完整名稱，所以用結尾比對。"""
    for amod in list(sys.modules):
        if amod.endswith(absolute_package_str):
            mod = importlib.import_module(amod)
            if not hasattr(mod, key):
                raise AttributeError("模組 %s 沒有 %s" % (amod, key))
            return getattr(mod, key)
    raise ValueError("找不到結尾是 %s 的模組（MPFB 有沒有啟用？）" % absolute_package_str)


def mpfb_services():
    """回傳常用的 MPFB 服務類別。"""
    names = {
        "HumanService": "mpfb.services.humanservice",
        "AssetService": "mpfb.services.assetservice",
        "ExportService": "mpfb.services.exportservice",
        "ObjectService": "mpfb.services.objectservice",
        "LocationService": "mpfb.services.locationservice",
        "TargetService": "mpfb.services.targetservice",
        "RigService": "mpfb.services.rigservice",
    }
    return {key: dynamic_import(mod, key) for key, mod in names.items()}


def mpfb_human_object_properties():
    return dynamic_import("mpfb.entities.objectproperties", "HumanObjectProperties")


def ensure_addon(module_suffix):
    """確認外掛已啟用；沒有的話照第 0 步 0.2 的備案用 addon_enable 啟用。回傳完整模組名稱。"""
    import bpy
    import addon_utils
    for key in bpy.context.preferences.addons.keys():
        if key == module_suffix or key.endswith("." + module_suffix):
            return key
    for mod in addon_utils.modules():
        name = mod.__name__
        if name == module_suffix or name.endswith("." + module_suffix):
            bpy.ops.preferences.addon_enable(module=name)
            return name
    raise RuntimeError("找不到外掛 %s" % module_suffix)


# ---------------------------------------------------------------------------
# 成年護欄：檢查 MPFB 實際載入的 macro 形狀鍵
# ---------------------------------------------------------------------------
MINOR_TARGET_WORDS = ("baby", "child")


def minor_macro_targets(basemesh, TargetService):
    """回傳名稱含 baby、child 的 macro 形狀鍵（含權重）。應該永遠是空的。"""
    bad = []
    keys = basemesh.data.shape_keys
    if not keys:
        return bad
    for kb in keys.key_blocks:
        if not kb.name.startswith("$md"):
            continue
        decoded = TargetService.decode_shapekey_name(kb.name)
        if any(word in decoded for word in MINOR_TARGET_WORDS):
            bad.append({"name": decoded, "value": round(float(kb.value), 6)})
    return bad


def macro_target_values(basemesh, TargetService):
    """目前所有 macro 形狀鍵（解碼後的名稱 -> 權重）。"""
    out = {}
    keys = basemesh.data.shape_keys
    if not keys:
        return out
    for kb in keys.key_blocks:
        if kb.name.startswith("$md"):
            out[TargetService.decode_shapekey_name(kb.name)] = round(float(kb.value), 6)
    return out


def default_macro(TargetService, years, gender, weight=0.5, height=0.5, muscle=0.5):
    """組出 create_human() 用的 macro_detail_dict；年齡一律經過成年護欄。"""
    macro = TargetService.get_default_macro_info_dict()
    macro["age"] = adult_age_value(years)
    macro["gender"] = float(gender)
    macro["weight"] = float(weight)
    macro["height"] = float(height)
    macro["muscle"] = float(muscle)
    return macro


# ---------------------------------------------------------------------------
# 命令列與輸出
# ---------------------------------------------------------------------------
def script_args():
    """Blender 的命令列參數裡，`--` 後面的才是給腳本的。"""
    if "--" in sys.argv:
        return sys.argv[sys.argv.index("--") + 1:]
    return []


def sha256_file(path, chunk=1024 * 1024):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        while True:
            b = f.read(chunk)
            if not b:
                break
            h.update(b)
    return h.hexdigest()


def blender_info():
    import bpy
    return {
        "version_string": bpy.app.version_string,
        "version": list(bpy.app.version),
        "build_hash": bpy.app.build_hash.decode() if isinstance(bpy.app.build_hash, bytes) else str(bpy.app.build_hash),
        "background": bool(bpy.app.background),
        "online_access": bool(getattr(bpy.app, "online_access", False)),
    }


def write_json(path, data):
    """結果 JSON 一律最後才寫；runner 用「檔案存在而且 passed 為 true」判斷這一步有沒有過。"""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = dict(data)
    data.setdefault("written_at", time.strftime("%Y-%m-%dT%H:%M:%S"))
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    os.replace(tmp, path)
    print("已寫出", path)


def remove_if_exists(path):
    if os.path.exists(path):
        os.remove(path)
