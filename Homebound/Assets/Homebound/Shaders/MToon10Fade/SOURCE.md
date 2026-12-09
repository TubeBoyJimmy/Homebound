# 來源

- UniVRM v0.131.4（https://github.com/vrm-c/UniVRM ，tag `v0.131.4`），`Packages/VRM10/MToon10/Shaders` 的 URP 版：
  `vrmc_materials_mtoon_urp.shader` 和所有 `.hlsl`（內建管線版的 `vrmc_materials_mtoon.shader` 沒有複製）。
- 授權：MIT，`LICENSE.md` 是 tag `v0.131.4` 根目錄 `LICENSE.txt` 的原文
  （2026-12-06 讀 https://raw.githubusercontent.com/vrm-c/UniVRM/v0.131.4/LICENSE.txt）。
- 《Homebound》的修改（2026-12-06，角色「虛化」）：見 `vrmc_materials_mtoon_urp.shader` 開頭的註解；新增的檔案是 `hb_character_fade.hlsl`。
- 《Homebound》的修改（2026-12-07，背景乘客的「換色」）：同樣見 `vrmc_materials_mtoon_urp.shader` 開頭的註解；新增的檔案是 `hb_recolor.hlsl`。
- 《Homebound》的修改（2026-12-10，移動向量）：最後面多一個 `"LightMode" = "MotionVectors"` 的 pass（時間累積的抗鋸齒、放大用；蒙皮網格、描邊那一圈、虛化、剪下都照顧到），
  新增的檔案是 `hb_motion_vectors.hlsl`。套件升級時這個 pass 照樣加在最後面（前面的 pass 序號不變）。
