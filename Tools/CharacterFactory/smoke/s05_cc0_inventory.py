# -*- coding: utf-8 -*-
"""
第 0 步 0.5：列出 MPFB 已安裝的衣服、頭髮、拓樸（與其他身體部件），加上每一項的授權，產生 cc0_inventory.json。

用途：
  - 照 MPFB 範例 08_listing_installed_clothes.py 的做法用 AssetService 列出素材；
    但改用不載入縮圖的 list_mhclo_assets／list_proxy_assets／list_mhmat_assets（同一個 AssetService），
    避免把素材縮圖讀進記憶體（素體、皮膚的縮圖不給 Agent 看）。
  - 每一項都對照已安裝的素材包 JSON（packs/*.json）的 license 欄位，並讀素材檔開頭的授權註解。
    對不到素材包、或授權不是 CC0 的，一律標成「不可用」（CC-BY 另外標出來）。
  - 記錄每一項來自哪個資料根目錄（MPFB 內建資料 or 使用者資料夾裡的素材包）。
  - 拓樸、衣服、頭髮另外記錄 OBJ 的頂點數、面數、三角形數（只讀文字，不算圖）。
  - 依設計文件 §3.11 的 R2 排除清單，對名稱或標籤明顯相關的項目加上「人工確認」註記（例如運動服）。

用法：
  blender.exe --background --python-exit-code 1 --python s05_cc0_inventory.py -- [--out <json>]
  預設輸出：Tools/CharacterFactory/out/cc0_inventory.json

不開視窗、不算圖、不截圖；不打開任何圖片檔。
"""

import json
import os
import sys

sys.dont_write_bytecode = True  # 不在 smoke 資料夾留下 __pycache__（這個資料夾會進 git）
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_smoke_common as C  # noqa: E402

import bpy  # noqa: E402

CC0_HEADER = "explicitly released as CC0"
# 2026-12-06 讀官方素材包頁面（https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html）：
# 列出 94 項、作者都是 makehuman_system、授權都是 CC0。
OFFICIAL_PACK_PAGES = {
    "makehuman_system_assets": {
        "url": "https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html",
        "download": "https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip",
        "page_items": 94,
        "page_licenses": {"CC0": 94},
        "read_on": "2026-12-06",
    }
}
# (子資料夾, 列表函式, 素材類型) —— 前三個是 0.5 要求的「衣服、頭髮、拓樸」
CATEGORIES = [
    ("clothes", "list_mhclo_assets", "mhclo"),
    ("hair", "list_mhclo_assets", "mhclo"),
    ("proxymeshes", "list_proxy_assets", "proxy"),
    ("eyes", "list_mhclo_assets", "mhclo"),
    ("eyebrows", "list_mhclo_assets", "mhclo"),
    ("eyelashes", "list_mhclo_assets", "mhclo"),
    ("teeth", "list_mhclo_assets", "mhclo"),
    ("tongue", "list_mhclo_assets", "mhclo"),
    ("skins", "list_mhmat_assets", "mhmat"),
]
# R2 排除清單（§3.11）裡，可以從名稱／標籤看出來的項目；只加註記，最後由人工確認
R2_KEYWORDS = {
    "sport": "運動服（R2 排除清單：運動服／ジャージ），人工確認",
    "school": "可能是學生制服（R2），人工確認",
    "uniform": "可能是制服（R2），人工確認",
    "sailor": "水手領（R2 排除清單），人工確認",
    "pigtail": "雙馬尾（R2 排除清單），人工確認",
    "twintail": "雙馬尾（R2 排除清單），人工確認",
    "ribbon": "緞帶（R2 排除清單），人工確認",
}


def parse():
    args = C.script_args()
    out = os.path.join(C.OUT_DIR, "cc0_inventory.json")
    i = 0
    while i < len(args):
        if args[i] == "--out":
            out = args[i + 1]
            i += 2
        else:
            raise SystemExit("不認得的參數：%s" % args[i])
    return out


def read_text_head(path, limit=6000):
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        return f.read(limit)


def parse_asset_header(path):
    """讀素材檔（mhclo／proxy／mhmat）的文字設定：name、tag、obj_file、description、授權註解。"""
    info = {"tags": [], "obj_file": None, "name": None, "description": None, "header_cc0": False}
    head = read_text_head(path)
    info["header_cc0"] = CC0_HEADER in head
    for line in head.splitlines():
        s = line.strip()
        if s.startswith("tag "):
            info["tags"].append(s[4:].strip())
        elif s.startswith("obj_file "):
            info["obj_file"] = s[9:].strip()
        elif s.startswith("name ") and info["name"] is None:
            info["name"] = s[5:].strip()
        elif s.startswith("description "):
            info["description"] = s[12:].strip()
    return info


def obj_stats(path):
    verts = faces = tris = 0
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        for line in f:
            if line.startswith("v "):
                verts += 1
            elif line.startswith("f "):
                n = len(line.split()) - 1
                faces += 1
                tris += max(0, n - 2)
    return {"vertices": verts, "faces": faces, "triangles": tris}


def classify_root(path, roots):
    p = os.path.normcase(os.path.abspath(path))
    for label, root in roots.items():
        if root and p.startswith(os.path.normcase(os.path.abspath(root)) + os.sep):
            return label
    return "unknown"


def main():
    out = parse()
    C.remove_if_exists(out)
    S = C.mpfb_services()
    AssetService, LocationService = S["AssetService"], S["LocationService"]

    roots = {
        "user_data（使用者資料夾，素材包裝在這裡）": LocationService.get_user_data(),
        "mpfb_data（MPFB 內建資料）": LocationService.get_mpfb_data(),
        "mh_user_data（MakeHuman 使用者資料）": LocationService.get_mh_user_data(),
        "second_root（第二素材根目錄）": LocationService.get_second_root(),
    }

    # 已安裝的素材包與其授權
    AssetService.rescan_pack_metadata()
    packs_dir = LocationService.get_user_data("packs")
    pack_meta = {}
    asset_to_pack = {}
    for pack_name in AssetService.get_pack_names():
        with open(os.path.join(packs_dir, pack_name + ".json"), "r", encoding="utf-8") as f:
            meta = json.load(f)
        pack_meta[pack_name] = meta
        for asset_name, item in meta.items():
            asset_to_pack.setdefault(asset_name, []).append((pack_name, item))
    packs = {}
    for name, meta in pack_meta.items():
        lic = {}
        for item in meta.values():
            key = str(item.get("license", "")).strip() or "（空白）"
            lic[key] = lic.get(key, 0) + 1
        packs[name] = {"items": len(meta), "licenses": lic, "official_page": OFFICIAL_PACK_PAGES.get(name),
                       "usable_cc0": set(lic.keys()) == {"CC0"}}

    categories = {}
    totals = {"assets": 0, "usable_cc0": 0, "not_usable": 0, "cc_by": 0, "needs_review": 0}
    for subdir, func_name, _atype in CATEGORIES:
        func = getattr(AssetService, func_name)
        files = sorted(str(p) for p in func(subdir))
        items = []
        for full_path in files:
            base = os.path.basename(full_path)
            name = os.path.splitext(base)[0]
            hdr = parse_asset_header(full_path)
            matches = asset_to_pack.get(name, [])
            # skins 的素材名稱就是 mhmat 的檔名；eyes 的材質在 eyes/materials（另外列在 eye_materials）
            pack_names = [m[0] for m in matches]
            licenses = sorted({str(m[1].get("license", "")).strip() for m in matches})
            authors = sorted({str(m[1].get("author", "")).strip() for m in matches})
            license_value = licenses[0] if len(licenses) == 1 else (licenses or None)
            is_cc_by = any("BY" in str(lic).upper() for lic in licenses)
            reasons = []
            if not matches:
                reasons.append("對不到任何素材包 JSON：授權不明，不使用")
            if licenses and licenses != ["CC0"]:
                reasons.append("素材包 JSON 的授權不是 CC0：%s" % licenses)
            if not hdr["header_cc0"]:
                reasons.append("素材檔開頭沒有 CC0 宣告")
            usable = not reasons
            review = []
            hay = (" ".join([name] + hdr["tags"] + [hdr["description"] or ""])).lower()
            for kw, note in R2_KEYWORDS.items():
                if kw in hay:
                    review.append(note)
            if subdir == "skins":
                review.append("皮膚貼圖（素體）：Agent 不開圖、不看外觀；young 指 MakeHuman 的 25 歲錨點")
            entry = {
                "name": name,
                "file": base,
                "full_path": full_path,
                "root": classify_root(full_path, roots),
                "packs": pack_names,
                "license": license_value,
                "authors": authors,
                "file_header_says_cc0": hdr["header_cc0"],
                "tags": hdr["tags"],
                "description": hdr["description"],
                "usable_cc0": usable,
                "not_usable_reasons": reasons,
                "cc_by": is_cc_by,
                "review_notes": review,
            }
            if hdr["obj_file"]:
                obj_path = os.path.join(os.path.dirname(full_path), hdr["obj_file"])
                entry["obj_file"] = hdr["obj_file"]
                entry["obj_stats"] = obj_stats(obj_path) if os.path.isfile(obj_path) else None
            items.append(entry)
            totals["assets"] += 1
            totals["usable_cc0" if usable else "not_usable"] += 1
            totals["cc_by"] += 1 if is_cc_by else 0
            totals["needs_review"] += 1 if review else 0
        categories[subdir] = {"count": len(items), "usable_cc0": sum(1 for i in items if i["usable_cc0"]), "items": items}

    # 眼睛材質（eyes/materials/*.mhmat）另外列，對照素材包裡的眼睛材質名稱
    eye_mats = []
    for full_path in sorted(str(p) for p in AssetService.list_mhmat_assets("eyes")):
        name = os.path.splitext(os.path.basename(full_path))[0]
        matches = asset_to_pack.get(name, [])
        hdr = parse_asset_header(full_path)
        lic = sorted({str(m[1].get("license", "")) for m in matches})
        eye_mats.append({"name": name, "full_path": full_path, "packs": [m[0] for m in matches], "license": lic,
                         "file_header_says_cc0": hdr["header_cc0"],
                         "usable_cc0": bool(matches) and lic == ["CC0"] and hdr["header_cc0"]})
    categories["eye_materials"] = {"count": len(eye_mats), "usable_cc0": sum(1 for i in eye_mats if i["usable_cc0"]), "items": eye_mats}

    # 素材包 JSON 裡有、但 API 沒列出的項目（檢查漏列）
    listed = set()
    for cat in categories.values():
        for i in cat["items"]:
            listed.add(i["name"])
    unlisted = sorted(n for n in asset_to_pack if n not in listed)

    mpfb_mod = sys.modules.get(C.ensure_addon("mpfb"))
    result = {
        "step": "0.5",
        "description": "MPFB 已安裝素材的授權清單。usable_cc0 = 素材包 JSON 寫 CC0 而且素材檔開頭有 CC0 宣告；其餘一律不用。",
        "blender": C.blender_info(),
        "mpfb_version": getattr(mpfb_mod, "VERSION", None),
        "data_roots": roots,
        "packs": packs,
        "totals": totals,
        "categories": categories,
        "pack_items_not_listed_by_api": unlisted,
        "cc_by_assets": [i["full_path"] for c in categories.values() for i in c["items"] if i.get("cc_by")],
        "not_usable_assets": [i["full_path"] for c in categories.values() for i in c["items"] if not i["usable_cc0"]],
    }
    result["passed"] = bool(categories["clothes"]["count"] and categories["hair"]["count"] and categories["proxymeshes"]["count"])
    print("通過" if result["passed"] else "失敗", "：0.5 清單；", totals)
    C.write_json(out, result)
    if not result["passed"]:
        raise SystemExit(1)


main()
