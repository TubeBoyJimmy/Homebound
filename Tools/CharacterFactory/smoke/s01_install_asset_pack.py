# -*- coding: utf-8 -*-
"""
把 MakeHuman 的 makehuman_system_assets（CC0）素材包裝進 MPFB（Blender 背景模式執行）。

用途：
  - 先檢查 zip：SHA256 要和下載時記下的值相同；成員路徑不能是絕對路徑、不能有 ..；
    副檔名只能是素材格式（沒有 .py 之類的程式）；packs/makehuman_system_assets.json 裡每一項都是 CC0。
  - 再用 MPFB 自己的安裝運算子 bpy.ops.mpfb.load_pack(filepath=...)（素材庫面板的「Load pack from zip file」）。
    它會先跑 AssetService.check_asset_pack_zip()，再解壓到 MPFB 的使用者資料夾
    （LocationService.get_user_data()，免安裝版裡是 portable/extensions/.user/user_default/mpfb/data）。
  - 運算子不論成敗都回傳 FINISHED，所以這裡用事後條件判斷：
    AssetService.check_if_modern_makehuman_system_assets_installed() 要是 (True, True)。
    另外 runner 會在新的 Blender 程序裡再跑一次 s00_env_check.py 確認。

用法：
  blender.exe --background --python-exit-code 1 --python s01_install_asset_pack.py -- \
      [--zip <makehuman_system_assets_cc0.zip>] [--sha256 <預期的 SHA256>] [--out <json>]

不開視窗、不算圖、不連網路；不打開素材裡的圖片。
"""

import json
import os
import posixpath
import sys
import zipfile

sys.dont_write_bytecode = True  # 不在 smoke 資料夾留下 __pycache__（這個資料夾會進 git）
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_smoke_common as C  # noqa: E402

import bpy  # noqa: E402

# 2026-12-06 從 https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip
# 下載；官方沒有提供校驗碼，這是下載後自己算的值。
DEFAULT_ZIP = "E:/Dev/downloads/makehuman-system-assets/makehuman_system_assets_cc0.zip"
DEFAULT_SHA256 = "b542127a8e25547c7c29c19f2d1d2adb9a664c80396ecd694095dbc8028a0107"
PACK_JSON = "packs/makehuman_system_assets.json"
ALLOWED_TOP = {"clothes", "eyebrows", "eyelashes", "eyes", "hair", "packs", "proxymeshes", "skins", "teeth", "tongue"}
ALLOWED_EXT = {"png", "thumb", "mhmat", "obj", "mhclo", "proxy", "mhw", "json"}


def parse():
    args = C.script_args()
    opts = {"zip": DEFAULT_ZIP, "sha256": DEFAULT_SHA256, "out": os.path.join(C.SMOKE_OUT_DIR, "asset_pack_install.json")}
    i = 0
    while i < len(args):
        key = args[i].lstrip("-")
        if key not in opts:
            raise SystemExit("不認得的參數：%s" % args[i])
        opts[key] = args[i + 1]
        i += 2
    return opts


def inspect_zip(path):
    """只讀 zip 的目錄和授權 JSON，不解壓。回傳 (問題清單, 摘要)。"""
    problems = []
    with zipfile.ZipFile(path) as zf:
        names = zf.namelist()
        for n in names:
            if n.startswith("/") or "\\" in n or ":" in n:
                problems.append("可疑的路徑：" + n)
            parts = posixpath.normpath(n).split("/")
            if ".." in parts:
                problems.append("路徑含 ..：" + n)
            top = n.split("/", 1)[0]
            if top not in ALLOWED_TOP:
                problems.append("沒預期到的最上層資料夾：" + n)
            if not n.endswith("/"):
                ext = n.rsplit(".", 1)[-1].lower() if "." in n.rsplit("/", 1)[-1] else ""
                if ext not in ALLOWED_EXT:
                    problems.append("沒預期到的副檔名：" + n)
        if PACK_JSON not in names:
            problems.append("缺少 " + PACK_JSON)
            pack = {}
        else:
            pack = json.loads(zf.read(PACK_JSON).decode("utf-8"))
        total = sum(i.file_size for i in zf.infolist())
    licenses = {}
    for name, meta in pack.items():
        lic = str(meta.get("license", "")).strip()
        licenses[lic] = licenses.get(lic, 0) + 1
        if lic.upper() != "CC0":
            problems.append("非 CC0 的項目：%s（%s）" % (name, lic))
    summary = {"entries": len(names), "uncompressed_bytes": total, "pack_items": len(pack), "licenses": licenses}
    return problems, summary


def count_files(root):
    n = 0
    for _dirpath, _dirs, files in os.walk(root):
        n += len(files)
    return n


def main():
    opts = parse()
    out = opts["out"]
    C.remove_if_exists(out)
    result = {"step": "asset_pack_install", "zip": os.path.abspath(opts["zip"]), "blender": C.blender_info()}

    if not os.path.isfile(opts["zip"]):
        raise SystemExit("找不到素材包：%s" % opts["zip"])
    digest = C.sha256_file(opts["zip"])
    result["sha256"] = digest
    result["sha256_expected"] = opts["sha256"].lower()
    result["sha256_match"] = digest == opts["sha256"].lower()
    if not result["sha256_match"]:
        result["passed"] = False
        C.write_json(out, result)
        raise SystemExit("SHA256 不符，停止安裝")

    problems, summary = inspect_zip(opts["zip"])
    result["zip_summary"] = summary
    result["zip_problems"] = problems
    if problems:
        result["passed"] = False
        C.write_json(out, result)
        raise SystemExit("zip 檢查不通過，停止安裝：%d 個問題" % len(problems))

    S = C.mpfb_services()
    AssetService = S["AssetService"]
    LocationService = S["LocationService"]
    result["mpfb_check_asset_pack_zip"] = AssetService.check_asset_pack_zip(opts["zip"])  # None 表示格式正確
    user_data = LocationService.get_user_data()
    result["user_data"] = user_data
    result["files_before"] = count_files(user_data)

    method = "bpy.ops.mpfb.load_pack"
    try:
        ret = bpy.ops.mpfb.load_pack(filepath=os.path.abspath(opts["zip"]))
        result["operator_return"] = sorted(ret)
    except Exception as exc:  # 背景模式缺 context 時的備案：照運算子的同一套流程
        result["operator_error"] = repr(exc)
        method = "fallback: check_asset_pack_zip + extractall(get_user_data()) + update_all_asset_lists"
        if AssetService.check_asset_pack_zip(opts["zip"]) is not None:
            raise
        with zipfile.ZipFile(opts["zip"]) as zf:
            zf.extractall(user_data)
        AssetService.update_all_asset_lists()
    result["install_method"] = method

    AssetService.rescan_pack_metadata()
    pack_installed, brown_installed = AssetService.check_if_modern_makehuman_system_assets_installed()
    result["post_condition"] = {
        "pack_json_installed": bool(pack_installed),
        "brown_mhmat_installed": bool(brown_installed),
        "pack_names": AssetService.get_pack_names(),
        "assets_in_pack": len(AssetService.get_asset_names_in_pack("makehuman_system_assets")),
        "files_after": count_files(user_data),
    }
    result["passed"] = bool(pack_installed and brown_installed)
    print("通過" if result["passed"] else "失敗", "：素材包安裝", result["post_condition"])
    C.write_json(out, result)
    if not result["passed"]:
        raise SystemExit(1)


main()
