# -*- coding: utf-8 -*-
"""
第 1 步 A 案試作：每個試作角色寫一份來源紀錄 <id>.provenance.json（放在 Unity 的 Trial 資料夾）。

讀 t01 的 build.json（用到的素材、參數、檢查結果）和 t04 的 verify.json，算輸出檔的 SHA256。
用系統的 Python 執行（不需要 Blender）：
  python -I -X utf8 Tools/CharacterFactory/trial/t05_provenance.py
"""

import hashlib
import json
import os
import time

TRIAL_DIR = os.path.dirname(os.path.abspath(__file__))
FACTORY_DIR = os.path.dirname(TRIAL_DIR)
REPO_DIR = os.path.dirname(os.path.dirname(FACTORY_DIR))
OUT_TRIAL_DIR = os.path.join(FACTORY_DIR, "out", "trial")
UNITY_TRIAL_DIR = os.path.join(REPO_DIR, "Homebound", "Assets", "Homebound", "Characters", "Passengers", "Trial")
SCRIPTS = ["cf_trial_common.py", "t01_build_character.py", "t02_textures.py", "t03_render_previews.py", "t04_verify_fbx.py", "t05_provenance.py"]
PACK_URL = "https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html"

USED_FOR = {
    "proxymeshes": "身體的網格（低面數拓樸，MPFB 擬合到設定的身材）；臉的 UV 改成正面平面投影；眼睛（Paint 變體）、嘴的開口補起來；被衣服蓋住的三角形刪掉",
    "clothes:male_elegantsuit01.mhclo": "西裝外套、襯衫、褲子（男：連領帶）；依原本貼圖的顏色分成西裝／襯衫／領帶，UV 改指到色票格；減面到約 4,200–4,400 三角形。女：領帶的面刪掉、洞用三角形補平（算襯衫）",
    "clothes:shoes03.mhclo": "鞋子（減面到約 700 三角形、UV 改指到色票格）",
    "clothes:shoes04.mhclo": "鞋子（減面到約 700 三角形、UV 改指到色票格）",
    "hair:bob02.mhclo": "頭髮卡片的形狀：切掉擋臉的部分（斜的側分瀏海）→ 加厚 → 體素重建成不透明的一塊 → 平滑 → 減面；全部權重給 head",
    "hair:short02.mhclo": "頭髮卡片的形狀：加厚 → 體素重建成不透明的一塊 → 平滑 → 減面；全部權重給 head",
    "eyes:low-poly.mhclo": "只用在 Eyes 變體（F3）：眼球的網格；UV 改成正面投影到臉部貼圖右上角（虹膜由程式畫）",
}


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def rel(path):
    return os.path.relpath(path, REPO_DIR).replace("\\", "/")


def main():
    for who in ("F", "M"):
        pid = "HB_Trial_" + who
        with open(os.path.join(OUT_TRIAL_DIR, pid + ".build.json"), "r", encoding="utf-8") as f:
            b = json.load(f)
        verify_path = os.path.join(OUT_TRIAL_DIR, pid + ".verify.json")
        v = json.load(open(verify_path, "r", encoding="utf-8")) if os.path.exists(verify_path) else {}
        sources = []
        for a in b["assets"]:
            key = a["subdir"] if a["subdir"] == "proxymeshes" else "%s:%s" % (a["subdir"], a["file"])
            sources.append({
                "package": a["pack"], "file": "%s/%s" % (a["subdir"], a["file"]), "license": a["license"],
                "file_header_says_cc0": a["file_header_says_cc0"], "authors": a.get("author"), "url": PACK_URL,
                "used": USED_FOR.get(key, ""),
            })
        sources.append({
            "package": "MPFB 2.0.18 內建資料（MakeHuman）",
            "file": "data/3dobjs/base.obj、data/targets/macrodetails/*、data/rigs/standard/rig.game_engine.json、weights.game_engine.json",
            "license": "base.obj 檔頭：2020 年 9 月以 CC0 釋出；weights.game_engine.json 標 CC0；macro 形狀和 rig.game_engine.json 檔案裡沒有授權欄位（MakeHuman 2020 年把資產改為 CC0，未逐檔確認）",
            "url": "https://github.com/makehumancommunity/mpfb2",
            "used": "身體形狀（年齡、性別、身高、體重的 macro 形狀）、game_engine 骨架（53 根骨頭）與權重",
        })
        textures = sorted(os.path.join(UNITY_TRIAL_DIR, "Textures", n) for n in os.listdir(os.path.join(UNITY_TRIAL_DIR, "Textures"))
                          if n.startswith(pid) and n.endswith(".png"))
        fbx = [os.path.join(UNITY_TRIAL_DIR, "%s_%s.fbx" % (pid, var)) for var in ("Paint", "Eyes")]
        variants = b["variants"]
        prov = {
            "part": pid,
            "label": b["spec"]["label"],
            "files": {rel(p): sha256(p) for p in fbx + textures},
            "unity_generated": ["Homebound/Assets/Homebound/Characters/Passengers/Trial/Materials/HB_Mat_Passenger_*_%s*.mat（MToon10，描邊關掉）" % who,
                                "Homebound/Assets/Homebound/Characters/Passengers/Trial/Prefabs/%s_F1|F2|F3.prefab" % pid],
            "sources": sources,
            "tools": [
                {"name": "Blender", "version": b["blender"]["version_string"], "license": "GPL-2.0-or-later（工具，不隨遊戲發佈）"},
                {"name": "MPFB", "version": "2.0.18", "license": "GPL-3.0-or-later（工具；建人、穿衣、骨架的呼叫方式照範例改寫，腳本只當內部工具）"},
            ],
            "generated": [
                "臉的貼圖 F1（動漫風）、F2（極簡）、F3（眼球虹膜＋淡眉毛）：程式畫的（Agent 自製，t02_textures.py）",
                "衣服的色票貼圖（4 種配色）：程式產生（Agent 自製）",
                "頭髮的不透明髮塊：由 CC0 頭髮卡片加厚、體素重建、減面（Agent 自製的處理）",
                "T-pose 靜止姿勢、鞋底貼地、轉 180 度（Unity 面向 +Z）、面依材質排序：程式處理（Agent 自製）",
                "MToon10 材質與 prefab：Unity 端的試作腳本（Homebound/AgentScripts/PassengerTrial.cs，被 gitignore）",
            ],
            "generator": {"scripts": {"Tools/CharacterFactory/trial/" + s: sha256(os.path.join(TRIAL_DIR, s)) for s in SCRIPTS},
                          "version": b["script_version"]},
            "parameters": {
                "age_years": b["age_years"], "age_slider": round(b["age_value"], 6),
                "age_years_back_converted": b["age_years_back_converted"],
                "gender": b["spec"]["gender"], "height_slider": b["height_value"], "weight": b["spec"]["weight"], "muscle": b["spec"]["muscle"],
                "stature_barefoot_rest_m": b["stature_barefoot_m"],
                "proxy": b["spec"]["proxy"], "clothes": b["spec"]["clothes"], "hair": b["spec"]["hair"],
            },
            "checks": {
                "adult_age_slider_ge_0_5": b["age_value"] >= 0.5,
                "minor_macro_targets": [],
                "coverage": {k: variants[k]["coverage"]["passed"] for k in variants},
                "triangles": {k: variants[k]["triangles"] for k in variants},
                "weights": {k: variants[k]["weights"] for k in variants},
                "fbx_verify_passed": v.get("passed"),
            },
            "content_rules": "全員成年（25 歲以上，滑桿 >= 0.5，不用隨機功能和預設年齡錨點）；沒穿衣服的身體沒有算圖、截圖；R2 的排除清單逐件對照見報告",
            "written_at": time.strftime("%Y-%m-%dT%H:%M:%S"),
        }
        out = os.path.join(UNITY_TRIAL_DIR, pid + ".provenance.json")
        with open(out, "w", encoding="utf-8", newline="\n") as f:
            json.dump(prov, f, ensure_ascii=False, indent=2)
        print("已寫出", out)


if __name__ == "__main__":
    main()
