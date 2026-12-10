# 語音伺服器交接包

這個資料夾要交給「跑語音模型的那台機器」上的 Agent：在那台架一個符合約定的日文語音合成 API，讓開發電腦從區域網路來要聲音。

1. 先讀 `HANDOFF.md`（目標、限制、驗收、要回報什麼）。
2. API 的約定在 `api-contract.md`（不能改；要改先回報）。
3. 參考實作在 `server/`，自我檢查在 `selfcheck/`，測試句子和聲音描述在 `samples/`。
4. 做完寫 `HANDOFF-RESULT.md`（格式在 `HANDOFF.md` §8），不要把金鑰寫進任何檔案。
