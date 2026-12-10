# selfcheck

對任何符合 `../api-contract.md` 的伺服器做自我檢查。只用 Python 標準函式庫（3.9 以上）。

```bash
export VOICELAB_API_KEY=<金鑰>      # 不要把金鑰寫在指令或檔案裡
python selfcheck.py --url http://<位址>:<連接埠> --out selfcheck-report.txt
python selfcheck.py --help          # 其他選項：--local-gpu、--save-audio、--vllm-omni --design-url ...
```

結束碼 0＝沒有 FAIL。報告是一份文字檔＋同名的 `.json`。

在寫這份的機器上跑過的對象：測試音調的後端（全過）、Supertonic 3 小引擎的後端（全過；它沒有設計聲音的能力所以那幾項是 SKIP，同樣的種子兩次不一樣所以是 WARN）、閘道＋假的 vLLM-Omni（全過）、直接接假的 vLLM-Omni（`--vllm-omni` 模式，沒有 voicelab 擴充的那幾項是 WARN／SKIP）。**真的大模型沒有跑過。**
