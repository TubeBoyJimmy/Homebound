# 路線 B（Windows 原生）：voicelab-server 直接載入官方的 qwen-tts 套件。【範本，沒有實測】
# 金鑰放在這個工作階段的環境變數（不要寫進這個檔）：$env:VOICELAB_API_KEY = "<隨機長字串>"
# 開機自動啟動：用「工作排程器」建一個「登入時」或「開機時」執行這個腳本的工作；金鑰改用系統的認證管理或
# 只有這個帳號讀得到的使用者環境變數提供。
Set-Location (Split-Path -Parent $PSScriptRoot)
& .\.venv\Scripts\python.exe run_server.py --backend qwen3_tts `
  --backend-opt design_model=<VoiceDesign 模型的資料夾> `
  --backend-opt base_model=<Base 模型的資料夾> `
  --asr faster_whisper --asr-opt model=kotoba-tech/kotoba-whisper-v2.0-faster `
  --host <這台機器的區域網路位址> --port 8090 --data-dir .\voicelab-data
