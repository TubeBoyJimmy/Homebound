# -*- coding: utf-8 -*-
"""
第 0 步 0.1、0.2：Blender 版本與外掛檢查（Blender 背景模式執行）。

用途：
  - 0.1：印出 Blender 版本，必須是 5.2.x。
  - 0.2：確認 MPFB 和 VRM Add-on 在背景模式已啟用而且真的載入（addon_utils.check），
         兩個外掛的運算子都註冊了（mpfb.load_pack、mpfb.refit_human、import_scene.vrm、export_scene.vrm），
         VRM Add-on 的 manifest 支援目前的 Blender 版本。
  - 順便記錄：免安裝版的 portable 路徑、MPFB 的資料夾、makehuman_system_assets 有沒有裝好
    （AssetService.check_if_modern_makehuman_system_assets_installed()），裝素材包之後再跑一次就是安裝的事後驗證。
  - 外掛沒啟用時，照第 0 步的備案用 bpy.ops.preferences.addon_enable 啟用（只影響這次執行）。

用法：
  blender.exe --background --python-exit-code 1 --python s00_env_check.py -- [--out <json 路徑>]
  預設輸出：Tools/CharacterFactory/out/smoke/env_check.json

不開視窗、不算圖、不連網路。
"""

import os
import sys

sys.dont_write_bytecode = True  # 不在 smoke 資料夾留下 __pycache__（這個資料夾會進 git）
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_smoke_common as C  # noqa: E402

import addon_utils  # noqa: E402
import bpy  # noqa: E402

try:
    import tomllib
except ImportError:  # pragma: no cover
    tomllib = None


def parse():
    args = C.script_args()
    out = os.path.join(C.SMOKE_OUT_DIR, "env_check.json")
    i = 0
    while i < len(args):
        if args[i] == "--out":
            out = args[i + 1]
            i += 2
        else:
            raise SystemExit("不認得的參數：%s" % args[i])
    return out


def version_tuple(text):
    return tuple(int(p) for p in str(text).split("."))


def addon_report(suffix):
    module_name = C.ensure_addon(suffix)
    mod = sys.modules.get(module_name)
    loaded_default, loaded_state = addon_utils.check(module_name)
    manifest = {}
    if mod is not None and tomllib is not None:
        mpath = os.path.join(os.path.dirname(mod.__file__), "blender_manifest.toml")
        if os.path.exists(mpath):
            with open(mpath, "rb") as f:
                manifest = tomllib.load(f)
    cur = tuple(bpy.app.version)
    vmin = manifest.get("blender_version_min")
    vmax = manifest.get("blender_version_max")
    supports = True
    if vmin and cur < version_tuple(vmin):
        supports = False
    if vmax and cur >= version_tuple(vmax):   # Blender 的 max 是「不含」
        supports = False
    return {
        "module": module_name,
        "enabled_in_preferences": module_name in bpy.context.preferences.addons.keys(),
        "addon_utils_check": {"loaded_default": bool(loaded_default), "loaded_state": bool(loaded_state)},
        "file": getattr(mod, "__file__", None),
        "manifest": {k: manifest.get(k) for k in ("id", "version", "blender_version_min", "blender_version_max", "license")},
        "manifest_supports_this_blender": supports,
    }


def main():
    out = parse()
    C.remove_if_exists(out)
    result = {"step": "0.1+0.2", "blender": C.blender_info()}

    # 0.1
    vs = bpy.app.version_string
    print("0.1 Blender 版本：", vs)
    result["check_0_1_version_is_5_2_x"] = vs.startswith("5.2.")

    # 免安裝版的路徑
    result["paths"] = {
        "USER": bpy.utils.resource_path("USER"),
        "LOCAL": bpy.utils.resource_path("LOCAL"),
        "extensions": bpy.utils.user_resource("EXTENSIONS"),
        "config": bpy.utils.user_resource("CONFIG"),
    }
    result["portable_in_use"] = os.path.basename(os.path.normpath(result["paths"]["USER"])).lower() == "portable"

    # 0.2
    result["addon_keys"] = sorted(bpy.context.preferences.addons.keys())
    print("0.2 已啟用的外掛：", result["addon_keys"])
    mpfb = addon_report("mpfb")
    vrm = addon_report("vrm")
    result["mpfb"] = mpfb
    result["vrm"] = vrm

    ops = {
        "mpfb.load_pack": "load_pack" in dir(bpy.ops.mpfb),
        "mpfb.refit_human": "refit_human" in dir(bpy.ops.mpfb),
        "import_scene.vrm": "vrm" in dir(bpy.ops.import_scene),
        "export_scene.vrm": "vrm" in dir(bpy.ops.export_scene),
        "export_scene.fbx": "fbx" in dir(bpy.ops.export_scene),
    }
    result["operators_registered"] = ops

    # MPFB 的資料夾與素材包狀態
    S = C.mpfb_services()
    LocationService = S["LocationService"]
    AssetService = S["AssetService"]
    pack_installed, brown_installed = AssetService.check_if_modern_makehuman_system_assets_installed()
    AssetService.rescan_pack_metadata()
    result["mpfb_paths"] = {
        "user_home": LocationService.get_user_home(),
        "user_data": LocationService.get_user_data(),
        "mpfb_data": LocationService.get_mpfb_data(),
        "mh_user_data": LocationService.get_mh_user_data(),
        "second_root": LocationService.get_second_root(),
    }
    result["system_assets"] = {
        "pack_json_installed": bool(pack_installed),
        "brown_mhmat_installed": bool(brown_installed),
        "pack_names": AssetService.get_pack_names(),
    }

    result["check_0_2_addons"] = (
        mpfb["enabled_in_preferences"] and mpfb["addon_utils_check"]["loaded_state"]
        and vrm["enabled_in_preferences"] and vrm["addon_utils_check"]["loaded_state"]
        and all(ops.values())
    )
    result["check_vrm_manifest_supports_blender"] = vrm["manifest_supports_this_blender"]
    result["check_no_online_access"] = not result["blender"]["online_access"]
    result["passed"] = bool(
        result["check_0_1_version_is_5_2_x"] and result["portable_in_use"]
        and result["check_0_2_addons"] and result["check_vrm_manifest_supports_blender"]
        and result["check_no_online_access"]
    )
    print("通過" if result["passed"] else "失敗", "：0.1／0.2")
    C.write_json(out, result)
    if not result["passed"]:
        raise SystemExit(1)


main()
