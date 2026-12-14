# 單機遊戲修改工具

兩款工具都適用於 Windows x64。下載 [原始碼 ZIP](https://github.com/charass74/game-tools/archive/refs/heads/main.zip) 後解壓縮，依遊戲選擇對應資料夾。

| 工具 | 適配版本 | 功能 | 建置腳本 |
| --- | --- | --- | --- |
| [ForgeTax](forgetax/) | Steam Build 25883842 | 調整鍛造、貢稅、加熱與每日劍胚，編輯存檔金錢和天數 | [build.ps1](forgetax/build.ps1) |
| [ShotTrick 1.2.1](shottrick/) | 《酒鬼女神的酒詭》Steam 1.0.1.3088 | 編輯手牌與存檔、查看酒杯資訊，選用即時發牌模組 | [Build.ps1](shottrick/Source/Build.ps1) |

## 使用前

1. 先核對遊戲版本。每款工具的建置指令和使用說明都在各自的資料夾。
2. 修改存檔或遊戲檔案前，先退出遊戲，等待 Steam 同步結束，再把原檔複製到其他位置。
3. 遊戲更新後請重新確認相容性。遇到版本校驗失敗時，先保留現有備份。

此處提供修改器原始碼及測試。遊戲本體、個人存檔與測試用遊戲檔案需自行準備。
