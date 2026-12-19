# Melos Traditional for Windows

## 繁體中文

[English (UK)](#english-uk) · [變更記錄](FORK-CHANGELOG.md) · [第三方致謝與授權](THIRD-PARTY-FORK.md) · [隱私](PRIVACY.md)

這是 [Melos V2.0.10](https://github.com/Yourkaikai/Melos/releases/tag/V2.0.10) 的非官方 Windows 分支，提供繁體歌詞，**也支援 Apple Music 的動態專輯封面**。

### 下載 Windows x64 預覽版

[下載安裝程式](https://github.com/ihangchou/melos-traditional/releases/download/v2.0.10-traditional.1/Melos-Traditional-Setup-win-x64.exe) · [發佈說明、SHA-256 與原始碼](https://github.com/ihangchou/melos-traditional/releases/tag/v2.0.10-traditional.1)

安裝前請先從系統匣退出正在執行的 Melos，再雙擊下載的 .exe。安裝包未簽章。需要的系統元件和驗證方法見發佈說明。

### 介面演示

#### Apple Music 實播截圖

以下是 Apple Music 在 Windows 實際播放時的 Melos 寬幅卡片。三張圖只裁切了視窗，沒有替換封面或歌詞。封面及歌詞的權利屬原權利人。

| 陳慧嫻〈夜機〉 | King Gnu〈AIZO〉 | Taylor Swift〈Lover〉 |
| --- | --- | --- |
| ![夜機：繁體中文歌詞](docs/assets/live-playback/night-flight.png) | ![AIZO：日文歌詞與羅馬字](docs/assets/live-playback/aizo.png) | ![Lover：英文同步歌詞](docs/assets/live-playback/lover.png) |

#### 非全螢幕：五種桌面卡片

用陳慧嫻〈夜機〉、King Gnu〈AIZO〉與 Taylor Swift〈Lover〉的歌名及歌手資訊示範。畫面由 Windows 原生介面渲染；封面和歌詞是示範素材，不是歌曲的官方內容。

| 寬幅旗艦（Widescreen） · 夜機 | 寬幅旗艦（Widescreen） · AIZO |
| --- | --- |
| ![寬幅旗艦，封面、播控與繁體歌詞](docs/assets/fork-demo/widescreen-priscilla-chan.png) | ![寬幅旗艦，日文歌詞與羅馬字](docs/assets/fork-demo/widescreen-king-gnu.png) |

**極簡歌詞條（Stripe） · AIZO**

![極簡歌詞條，日文與羅馬字](docs/assets/fork-demo/stripe-king-gnu.png)

| 方形黑膠 · 夜機 | 直版唱片 · Lover | 橫版唱片 · Lover |
| --- | --- | --- |
| ![方形黑膠卡片](docs/assets/fork-demo/square-sleeve-priscilla-chan.png) | ![直版唱片卡片](docs/assets/fork-demo/desktop-card-taylor-swift.png) | ![橫版唱片卡片](docs/assets/fork-demo/landscape-vinyl-taylor-swift.png) |

#### Focus 全螢幕

![繁體中文歌詞、封面取色與播放控制](docs/assets/fork-demo/traditional.png)

以上為 Melos 全螢幕介面在 Windows 上的渲染截圖。封面、歌詞與波形皆為示範資料，不是串流錄影。

| 日文羅馬字 | 韓語羅馬字 |
| --- | --- |
| ![日文歌詞與羅馬字](docs/assets/fork-demo/japanese.png) | ![韓文歌詞與羅馬字](docs/assets/fork-demo/korean.png) |
| **粵語粵拼** | **沒有同步歌詞時的波形** |
| ![粵語歌詞與粵拼](docs/assets/fork-demo/cantonese.png) | ![示範波形](docs/assets/fork-demo/waveform.png) |

### 動態專輯封面

支援的版型在歌曲開始播放後，才抓取 Apple Music 上可用的動態封面，不預載整張歌單。動畫還沒載好，或這首歌沒有動畫，就顯示靜態封面。

### 歌詞與介面

Stripe、Widescreen、桌面歌詞卡片和 Focus 全螢幕都從封面取色，封面邊緣漸融進背景。歌詞參考 Apple Music 的做法：唱到的那行清楚突出，手動捲動時，其他行也會變清晰。

Stripe 的長句跟著唱到的詞向前捲；放不下的歌名或歌手名稱則朝同一方向循環。找不到同步歌詞時，改顯示像 iPhone 靈動島的波形，隨實際播放的音訊變化。

中文歌優先用已核對的原名找歌詞，不猜歌名。

### 日文、韓文與粵語發音

發音標註顯示在原文歌詞下方，不取代原文。

- **日文羅馬字（rōmaji）：** 「君」→ `kimi`。
- **韓語羅馬字：** 「사랑해」→ `saranghae`。
- **粵語粵拼（Jyutping）：** 「你好」→ `nei5 hou2`。數字是聲調，只在辨識為粵語的歌曲上顯示。

### 貢獻者與致謝

- **此分支：** [I-hang Chou（@ihangchou）](https://github.com/ihangchou) 維護，提出介面與功能方向。
- **上游 Melos：** 感謝 [Yourkaikai](https://github.com/Yourkaikai)、AmorFate 與[上游貢獻者](https://github.com/Yourkaikai/Melos/graphs/contributors)。原有提交歷史、版權與授權聲明均保留。
- **ChatGPT 協作：** 協助部分程式修改、測試和文件。此分支不是 Melos、Apple 或 OpenAI 的官方發布。

### 在 Windows 上建置

需要 Windows x64、[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) 和 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。如需離線產生讀音標註，也請安裝 Python 3.12 x64。從專案根目錄執行：

    py -3.12 -m pip install --target src/AFMediaBar/Assets/Romanization/packages -r src/AFMediaBar/Assets/Romanization/requirements.txt
    dotnet build src/AFMediaBar/AFMediaBar.csproj -c Release
    dotnet test tests/AFMediaBar.Layout.Tests/AFMediaBar.Layout.Tests.csproj -c Release

[上游建置與使用說明](https://github.com/Yourkaikai/Melos/tree/V2.0.10)。本倉庫不包含個人設定、歌詞資料庫或動態封面快取。這個 fork 的安裝程式在上方的發佈頁，不使用原版 Melos 的自動更新。

### 授權

Melos 及此分支依 [GNU GPL-3.0-or-later](COPYING) 散布，保留 AF Media Bar 的 [MIT 聲明](LICENSE)；第三方素材各自沿用其授權，詳見[第三方致謝](THIRD-PARTY-FORK.md)。

---

## English (UK)

[繁體中文](#繁體中文) · [Changelog](FORK-CHANGELOG.md) · [Third-party credits and licences](THIRD-PARTY-FORK.md) · [Privacy](PRIVACY.md)

This unofficial Windows fork of [Melos V2.0.10](https://github.com/Yourkaikai/Melos/releases/tag/V2.0.10) displays lyrics in Traditional Chinese and **supports animated album covers from Apple Music**.

### Download the Windows x64 preview

[Download the installer](https://github.com/ihangchou/melos-traditional/releases/download/v2.0.10-traditional.1/Melos-Traditional-Setup-win-x64.exe) · [Release notes, SHA-256 checksums and sources](https://github.com/ihangchou/melos-traditional/releases/tag/v2.0.10-traditional.1)

Quit any running Melos from the notification area, then open the downloaded .exe. The installer is unsigned. See the release notes for prerequisites and verification instructions.

### Interface preview

[See three screenshots of live Apple Music playback](#apple-music-實播截圖) on Windows: ‘夜機’ by Priscilla Chan, ‘AIZO’ by King Gnu and ‘Lover’ by Taylor Swift. They show the Widescreen card, cropped to the window without replacing the artwork or lyrics. Artwork and lyrics belong to their respective rights holders.

[View the desktop cards and full-screen Focus](#介面演示). The desktop gallery shows Widescreen, Stripe (Lyric Strip), Square Sleeve, Portrait Vinyl and Landscape Vinyl. It uses the track and artist names for 夜機 by Priscilla Chan (陳慧嫻), AIZO by King Gnu and Lover by Taylor Swift. The artwork, lyrics and waveform data are made for the demo; the Windows rendering is from Melos itself.

### Animated album covers

Supported layouts fetch animated artwork from Apple Music when the track starts, not for the whole playlist in advance. The static cover stays on screen while the animation loads, or if there is no animation.

### Lyrics and layouts

Stripe, Widescreen, desktop lyric cards and full-screen Focus all pick up colours from the cover and blend its edges into the background. As in Apple Music, the line being sung stands out, and the other lines come into focus when you scroll by hand.

In Stripe, long lines move with the words as they are sung. Track titles and artist names scroll in one direction when they are too long to fit. If there are no synced lyrics, you see a Dynamic Island-style waveform driven by the sound that's playing.

For Chinese songs, the app looks up lyrics by a verified original title first, rather than guessing.

### Japanese, Korean and Cantonese pronunciation

Pronunciation guides appear below the original lyrics without replacing them.

- **Japanese rōmaji:** 君 → `kimi`.
- **Korean romanisation:** 사랑해 → `saranghae`.
- **Cantonese Jyutping:** 你好 → `nei5 hou2`. The numbers mark tones. Jyutping is shown only on tracks identified as Cantonese.

### Contributors and credits

- **This fork:** Maintained by [I-hang Chou (@ihangchou)](https://github.com/ihangchou), who set the direction for the interface and features.
- **Upstream Melos:** Thanks to [Yourkaikai](https://github.com/Yourkaikai), AmorFate and the [upstream contributors](https://github.com/Yourkaikai/Melos/graphs/contributors). The original commit history, copyright and licence notices are preserved.
- **ChatGPT assistance:** Helped with some code changes, tests and documentation. This fork is not an official release by Melos, Apple or OpenAI.

### Building on Windows

You will need Windows x64, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). For offline romanisation, also install Python 3.12 x64. From the project root, run:

    py -3.12 -m pip install --target src/AFMediaBar/Assets/Romanization/packages -r src/AFMediaBar/Assets/Romanization/requirements.txt
    dotnet build src/AFMediaBar/AFMediaBar.csproj -c Release
    dotnet test tests/AFMediaBar.Layout.Tests/AFMediaBar.Layout.Tests.csproj -c Release

See the [upstream build and usage instructions](https://github.com/Yourkaikai/Melos/tree/V2.0.10). The repository does not include personal settings, lyric databases or cached animated covers. The fork has its own Release downloads and does not use the upstream auto-update channel.

### Licence

Melos and this fork are distributed under the [GNU GPL-3.0-or-later](COPYING). The original AF Media Bar [MIT notice](LICENSE) is preserved. Third-party assets retain their own licences; see the [third-party credits](THIRD-PARTY-FORK.md).
