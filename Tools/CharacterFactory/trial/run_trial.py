# -*- coding: utf-8 -*-
"""
Homebound 乘客角色工廠：第 1 步「A 案試作」的總執行腳本（Blender 端）。

依序：
  t01  建角色、輸出 FBX、臉的貼圖、色票（女、男各一次；第一次會用二分法找身高滑桿，約 10 秒）
  t04  用乾淨的 Blender（--factory-startup）重新匯入 FBX 檢查
  t03  Blender 預覽圖（穿衣檢查通過才算圖）
  t05  來源紀錄（provenance）
Unity 端（匯入、MToon10 材質、prefab、車廂截圖、頭身比）用背景 Unity 跑 Homebound/AgentScripts 的
PassengerTrial.cs、PassengerTrialPlay.cs、PassengerMeasureEdit.cs（被 gitignore，只給試作用）。

用法：
  python -I -X utf8 E:/Dev/TestGame2/Tools/CharacterFactory/trial/run_trial.py [--blender <blender.exe>] [--who F|M|FM] [--no-render]
結果：Tools/CharacterFactory/out/trial/summary.json；每一步的紀錄在 out/trial/logs/。

規則：Blender 一律 --background，不開視窗、不開網路埠；工作目錄固定在 out/trial/。
"""

import json
import os
import subprocess
import sys
import time

TRIAL_DIR = os.path.dirname(os.path.abspath(__file__))
FACTORY_DIR = os.path.dirname(TRIAL_DIR)
OUT_DIR = os.path.join(FACTORY_DIR, "out", "trial")
LOG_DIR = os.path.join(OUT_DIR, "logs")
DEFAULT_BLENDER = "E:/Dev/Tools/blender-5.2/blender.exe"


def parse():
    args = sys.argv[1:]
    opts = {"blender": DEFAULT_BLENDER, "who": "FM", "render": True}
    i = 0
    while i < len(args):
        if args[i] == "--blender":
            opts["blender"] = args[i + 1]
            i += 2
        elif args[i] == "--who":
            opts["who"] = args[i + 1]
            i += 2
        elif args[i] == "--no-render":
            opts["render"] = False
            i += 1
        else:
            raise SystemExit("不認得的參數：%s" % args[i])
    return opts


def run(step, cmd, timeout=1800):
    os.makedirs(LOG_DIR, exist_ok=True)
    t0 = time.time()
    proc = subprocess.run(cmd, cwd=OUT_DIR, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=timeout)
    text = proc.stdout.decode("utf-8", errors="replace")
    log = os.path.join(LOG_DIR, step + ".log")
    with open(log, "w", encoding="utf-8") as f:
        f.write(text)
    entry = {"step": step, "exit_code": proc.returncode, "seconds": round(time.time() - t0, 1), "log": log,
             "passed": proc.returncode == 0}
    print("[%s] %s（%.1f 秒）" % ("通過" if entry["passed"] else "失敗", step, entry["seconds"]))
    return entry


def blender(opts, script, extra, factory=False):
    cmd = [opts["blender"], "--background"]
    if factory:
        cmd.append("--factory-startup")
    return cmd + ["--python-exit-code", "1", "--python", os.path.join(TRIAL_DIR, script), "--"] + extra


def main():
    opts = parse()
    os.makedirs(OUT_DIR, exist_ok=True)
    steps = []
    for who in opts["who"]:
        steps.append(run("t01_build_" + who, blender(opts, "t01_build_character.py", ["--who", who])))
        steps.append(run("t04_verify_" + who, blender(opts, "t04_verify_fbx.py", ["--who", who], factory=True)))
        if opts["render"]:
            steps.append(run("t03_render_" + who, blender(opts, "t03_render_previews.py", ["--who", who])))
    steps.append(run("t05_provenance", [sys.executable, "-I", "-X", "utf8", os.path.join(TRIAL_DIR, "t05_provenance.py")]))
    summary = {"generated_at": time.strftime("%Y-%m-%dT%H:%M:%S"), "steps": steps, "all_passed": all(s["passed"] for s in steps)}
    with open(os.path.join(OUT_DIR, "summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)
    print("全部通過" if summary["all_passed"] else "有失敗的步驟")
    return 0 if summary["all_passed"] else 1


if __name__ == "__main__":
    sys.exit(main())
