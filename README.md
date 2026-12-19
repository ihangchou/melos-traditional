# Melos Traditional for Windows

> **非官方社群 fork。** 本專案基於 [Yourkaikai/Melos V2.0.10](https://github.com/Yourkaikai/Melos/releases/tag/V2.0.10) 繼續開發。感謝 Yourkaikai、AmorFate 與所有上游貢獻者，保留上游歷史、作者與授權聲明。此分支的部分程式修改、測試與文件由 **ChatGPT 輔助完成**，並非 Melos、Apple 或 OpenAI 的官方產品或發布。

[English (UK)](README.en-GB.md) · [分支變更記錄](FORK-CHANGELOG.md) · [第三方致謝與授權](THIRD-PARTY-FORK.md)

## 分支功能

- 優先用已核對的中文原名找歌詞；不機翻或猜歌名。
- 繁體歌詞、日文與韓文羅馬音，以及已辨識粵語錄音的粵拼。
- 桌面、工作列與全螢幕歌詞版型、動態封面、長歌名和歌手名稱單向循環，以及無歌詞時的即時音量波形。

## 介面設計

這個分支延續 Melos 的多版型架構，視覺與動效參考 Apple Music 同步歌詞及 iPhone 靈動島，再為 Windows 播放介面調整。

- **讓各版型看起來像同一款播放器。** Stripe、Widescreen、桌面歌詞卡片與 Focus 全螢幕採一致的封面取色方向、字體層級與控制圖示風格。封面邊緣漸融入背景，而不是硬切出一條分界。
- **讓動效跟著音樂走。** 目前唱到的歌詞保持清晰，其餘行以柔化效果降低干擾；手動捲動瀏覽時保持可讀。Stripe 的長歌詞跟隨演唱進度向前移動，不來回擺動；過長的歌名和歌手名稱則採單向循環。
- **保留播放感，不填塞畫面。** 支援的版型在播放時才載入動態封面，切換時以靜態封面作後備；沒有同步歌詞時，以實際播放音訊驅動的圓角波形取代提示文字。

## 在 Windows 上建置

需要 Windows x64、[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) 和 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。如需離線轉音，也請安裝 Python 3.12 x64。從專案根目錄執行：

    py -3.12 -m pip install --target src/AFMediaBar/Assets/Romanization/packages -r src/AFMediaBar/Assets/Romanization/requirements.txt
    dotnet build src/AFMediaBar/AFMediaBar.csproj -c Release
    dotnet test tests/AFMediaBar.Layout.Tests/AFMediaBar.Layout.Tests.csproj -c Release

[上游建置與使用說明](https://github.com/Yourkaikai/Melos/tree/V2.0.10)。此分支先公開原始碼，未附私人安裝檔、個人設定、歌詞資料庫或動態封面快取；上游官方更新不等於此 fork 的更新。

## 授權

Melos 及此分支依 [GNU GPL-3.0-or-later](COPYING) 散布，保留 AF Media Bar 的 [MIT 聲明](LICENSE)；第三方素材各自沿用其授權，詳見[第三方致謝](THIRD-PARTY-FORK.md)。
