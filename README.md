# Melos Traditional for Windows

[English (UK)](README.en-GB.md) · [變更記錄](FORK-CHANGELOG.md) · [第三方致謝與授權](THIRD-PARTY-FORK.md)

這是 [Melos V2.0.10](https://github.com/Yourkaikai/Melos/releases/tag/V2.0.10) 的非官方 Windows 分支，提供繁體歌詞，**也支援 Apple Music 的動態專輯封面**。

## 動態專輯封面

歌曲有可用的動態封面時，支援的版型會在播到那首歌才載入，不會提前下載整張歌單的封面。等動畫載入時先顯示靜態封面；沒有動畫可用，就繼續顯示靜態封面。

## 歌詞與介面

Stripe、Widescreen、桌面歌詞卡片和 Focus 全螢幕共用封面取色規則，封面邊緣會融入背景。現在唱到的那行最清楚，手動捲動時則方便看清其他行。在 Stripe 裡，長句跟著唱到的詞往前移，不來回跑；顯示不下的歌名和歌手名稱才會單向循環。沒有同步歌詞時，波形跟著實際音訊變化。歌詞的視覺和互動參考 Apple Music，波形樣式參考 iPhone 靈動島。

中文歌優先用已核對的原名找歌詞，不猜歌名。日文與韓文歌詞可加上羅馬音，辨識為粵語的歌曲可顯示粵拼。

## 致謝

感謝 Yourkaikai、AmorFate 與上游貢獻者。這個分支保留原有提交歷史、版權及授權聲明。部分程式修改、測試和文件由 ChatGPT 輔助完成。本專案並非 Melos、Apple 或 OpenAI 官方發布。

## 在 Windows 上建置

需要 Windows x64、[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) 和 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。如需離線轉音，也請安裝 Python 3.12 x64。從專案根目錄執行：

    py -3.12 -m pip install --target src/AFMediaBar/Assets/Romanization/packages -r src/AFMediaBar/Assets/Romanization/requirements.txt
    dotnet build src/AFMediaBar/AFMediaBar.csproj -c Release
    dotnet test tests/AFMediaBar.Layout.Tests/AFMediaBar.Layout.Tests.csproj -c Release

[上游建置與使用說明](https://github.com/Yourkaikai/Melos/tree/V2.0.10)。此分支先公開原始碼，未附私人安裝檔、個人設定、歌詞資料庫或動態封面快取；上游官方更新不等於此 fork 的更新。

## 授權

Melos 及此分支依 [GNU GPL-3.0-or-later](COPYING) 散布，保留 AF Media Bar 的 [MIT 聲明](LICENSE)；第三方素材各自沿用其授權，詳見[第三方致謝](THIRD-PARTY-FORK.md)。
