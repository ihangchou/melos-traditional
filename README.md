# Melos Traditional for Windows

> **非官方社群 fork。** 本專案基於 [Yourkaikai/Melos V2.0.10](https://github.com/Yourkaikai/Melos/releases/tag/V2.0.10) 繼續開發。感謝 Yourkaikai、AmorFate 與所有上游貢獻者，保留上游歷史、作者與授權聲明。此分支的部分程式修改、測試與文件由 **ChatGPT 輔助完成**，並非 Melos、Apple 或 OpenAI 的官方產品或發布。

[English](README.en-US.md) · [分支變更記錄](FORK-CHANGELOG.md) · [第三方致謝與授權](THIRD-PARTY-FORK.md)

## 分支功能

- 優先用已核對的中文原名找歌詞；不機翻或猜歌名。
- 繁體歌詞、日文與韓文羅馬音，以及已辨識粵語錄音的粵拼。
- 桌面、工作列與全螢幕歌詞版型、動態封面、長歌名和歌手名稱單向循環，以及無歌詞時的即時音量波形。

## 在 Windows 上建置

需要 Windows x64、[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) 和 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。如需離線轉音，也請安裝 Python 3.12 x64。從專案根目錄執行：

    py -3.12 -m pip install --target src/AFMediaBar/Assets/Romanization/packages -r src/AFMediaBar/Assets/Romanization/requirements.txt
    dotnet build src/AFMediaBar/AFMediaBar.csproj -c Release
    dotnet test tests/AFMediaBar.Layout.Tests/AFMediaBar.Layout.Tests.csproj -c Release

[上游建置與使用說明](https://github.com/Yourkaikai/Melos/tree/V2.0.10)。此分支先公開原始碼，未附私人安裝檔、個人設定、歌詞資料庫或動態封面快取；上游官方更新不等於此 fork 的更新。

## 授權

Melos 及此分支依 [GNU GPL-3.0-or-later](COPYING) 散布，保留 AF Media Bar 的 [MIT 聲明](LICENSE)；第三方素材各自沿用其授權，詳見[第三方致謝](THIRD-PARTY-FORK.md)。
