# -*- coding: utf-8 -*-
"""
Homebound 乘客角色工廠：第 0 步「環境與冒煙測試」的總執行腳本。

用途：用系統的 Python 執行，依序呼叫 Blender 背景模式跑完不需要 Unity 的項目：
  0.1  Blender 版本（--python-expr）
  0.2  外掛檢查（s00_env_check.py）
  素材包  MPFB 還沒有 makehuman_system_assets 時才安裝（s01_install_asset_pack.py），裝完在新程序再檢查一次
  0.3  建人、game_engine 骨架、CC0 衣服、輸出 FBX（s03_build_export_fbx.py），
       再用乾淨的 Blender（--factory-startup）重新匯入檢查（s03_verify_fbx.py）
  0.4  年齡換算比對（s04_age_mapping.py）
  0.5  CC0 清單（s05_cc0_inventory.py -> out/cc0_inventory.json）
  0.7  改體重、年齡後骨架會不會重新擬合（s07_refit_check.py）
  0.6（匯入 Unity）、0.8（女主角頭身比）不在這裡。

用法：
  python -I -X utf8 E:/Dev/TestGame2/Tools/CharacterFactory/smoke/run_smoke.py [--blender <blender.exe>] [--install-pack]
    （-X utf8：在 Git Bash 等管線裡印中文不會亂碼；結果以 summary.json 為準）
    --blender       Blender 執行檔，預設 E:/Dev/Tools/blender-5.2/blender.exe（免安裝版）
    --install-pack  強制重新安裝素材包（預設只在還沒安裝時安裝）
  結果：Tools/CharacterFactory/out/smoke/summary.json；每一步的紀錄在 out/smoke/logs/。
  全部通過時結束碼為 0。

規則：Blender 一律 --background，不開視窗、不算圖、不截圖、不開網路埠；工作目錄固定在 out/，不在下載資料夾裡執行。
"""

import json
import os
import subprocess
import sys
import time

SMOKE_DIR = os.path.dirname(os.path.abspath(__file__))
FACTORY_DIR = os.path.dirname(SMOKE_DIR)
OUT_DIR = os.path.join(FACTORY_DIR, "out")
SMOKE_OUT = os.path.join(OUT_DIR, "smoke")
LOG_DIR = os.path.join(SMOKE_OUT, "logs")
DEFAULT_BLENDER = "E:/Dev/Tools/blender-5.2/blender.exe"


def parse():
    args = sys.argv[1:]
    opts = {"blender": DEFAULT_BLENDER, "install_pack": False}
    i = 0
    while i < len(args):
        if args[i] == "--blender":
            opts["blender"] = args[i + 1]
            i += 2
        elif args[i] == "--install-pack":
            opts["install_pack"] = True
            i += 1
        else:
            raise SystemExit("不認得的參數：%s" % args[i])
    return opts


def run(step, cmd, json_path=None, timeout=1800):
    os.makedirs(LOG_DIR, exist_ok=True)
    log_path = os.path.join(LOG_DIR, step.replace("/", "_") + ".log")
    if json_path and os.path.exists(json_path):
        os.remove(json_path)
    t0 = time.time()
    proc = subprocess.run(cmd, cwd=OUT_DIR, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=timeout)
    text = proc.stdout.decode("utf-8", errors="replace")
    with open(log_path, "w", encoding="utf-8") as f:
        f.write(text)
    entry = {"step": step, "exit_code": proc.returncode, "seconds": round(time.time() - t0, 1), "log": log_path}
    data = None
    if json_path:
        entry["json"] = json_path
        if os.path.exists(json_path):
            with open(json_path, "r", encoding="utf-8") as f:
                data = json.load(f)
            entry["passed"] = bool(data.get("passed")) and proc.returncode == 0
        else:
            entry["passed"] = False
            entry["error"] = "沒有產生結果 JSON（視為失敗）"
    else:
        entry["passed"] = proc.returncode == 0
    print("[%s] %s（%.1f 秒）" % ("通過" if entry["passed"] else "失敗", step, entry["seconds"]))
    return entry, data, text


def blender_cmd(blender, script, factory=False, extra=None):
    cmd = [blender, "--background"]
    if factory:
        cmd.append("--factory-startup")
    cmd += ["--python-exit-code", "1", "--python", os.path.join(SMOKE_DIR, script)]
    if extra:
        cmd += ["--"] + list(extra)
    return cmd


def main():
    opts = parse()
    os.makedirs(SMOKE_OUT, exist_ok=True)
    blender = opts["blender"]
    steps = []

    # 0.1
    entry, _, text = run("0.1_version", [blender, "--background", "--python-exit-code", "1", "--python-expr",
                                         "import bpy; print('VERSION=' + bpy.app.version_string)"])
    version = next((line.split("=", 1)[1].strip() for line in text.splitlines() if line.startswith("VERSION=")), None)
    entry["version"] = version
    entry["passed"] = entry["passed"] and bool(version) and version.startswith("5.2.")
    steps.append(entry)

    # 0.2
    env_json = os.path.join(SMOKE_OUT, "env_check.json")
    entry, env, _ = run("0.2_env_check", blender_cmd(blender, "s00_env_check.py"), env_json)
    steps.append(entry)

    # 素材包
    need_pack = opts["install_pack"] or not (env and env.get("system_assets", {}).get("pack_json_installed"))
    if need_pack:
        entry, _, _ = run("pack_install", blender_cmd(blender, "s01_install_asset_pack.py"),
                          os.path.join(SMOKE_OUT, "asset_pack_install.json"))
        steps.append(entry)
        entry, env, _ = run("0.2_env_check_after_pack", blender_cmd(blender, "s00_env_check.py"), env_json)
        sa = (env or {}).get("system_assets", {})
        entry["passed"] = entry["passed"] and bool(sa.get("pack_json_installed")) and bool(sa.get("brown_mhmat_installed"))
        steps.append(entry)

    # 0.3
    build_json = os.path.join(SMOKE_OUT, "build_fbx.json")
    entry, _, _ = run("0.3_build_export_fbx", blender_cmd(blender, "s03_build_export_fbx.py"), build_json)
    steps.append(entry)
    entry, _, _ = run("0.3_verify_fbx", blender_cmd(blender, "s03_verify_fbx.py", factory=True),
                      os.path.join(SMOKE_OUT, "verify_fbx.json"))
    steps.append(entry)

    # 0.4、0.5、0.7
    steps.append(run("0.4_age_mapping", blender_cmd(blender, "s04_age_mapping.py"),
                     os.path.join(SMOKE_OUT, "age_mapping.json"))[0])
    steps.append(run("0.5_cc0_inventory", blender_cmd(blender, "s05_cc0_inventory.py"),
                     os.path.join(OUT_DIR, "cc0_inventory.json"))[0])
    steps.append(run("0.7_refit_check", blender_cmd(blender, "s07_refit_check.py"),
                     os.path.join(SMOKE_OUT, "refit_check.json"))[0])

    summary = {
        "generated_at": time.strftime("%Y-%m-%dT%H:%M:%S"),
        "blender": blender,
        "not_run_here": ["0.6 匯入 Unity（要背景 Unity）", "0.8 女主角頭身比"],
        "steps": steps,
        "all_passed": all(s.get("passed") for s in steps),
    }
    with open(os.path.join(SMOKE_OUT, "summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)
    print("全部通過" if summary["all_passed"] else "有失敗的步驟", "->", os.path.join(SMOKE_OUT, "summary.json"))
    return 0 if summary["all_passed"] else 1


if __name__ == "__main__":
    sys.exit(main())
