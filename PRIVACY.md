# 隱私 / Privacy

## 繁體中文

這份說明只涵蓋此 fork 新增的功能。上游的線上歌詞與播放器整合仍依各服務的政策運作，見 [SECURITY.md](SECURITY.md)。

- **中文原名查找：** Apple Music 顯示英文歌名且符合查詢條件時，Melos 可將目前的歌名和歌手送到 Apple 的公開 iTunes 目錄，再用公開曲目 ID 查中文名稱。
- **動態封面：** 需要找目前播放歌曲的動畫時，Melos 可把歌手與歌名或專輯名稱、目錄地區送到 Apple 的公開目錄，並向 Apple 的專輯頁及媒體伺服器讀取公開封面。取得的封面影片可在本機快取；這些請求不帶 Apple Music 的登入憑證。
- **波形和發音：** 無同步歌詞時，支援的 Windows 版本可從本機 Apple Music 播放程序取樣，只在記憶體計算波形，不錄音、不上傳。日文、韓文與粵語發音標註也可由本機的字典產生。線上歌詞查詢本身仍需網路。

安全問題請依 [SECURITY.md](SECURITY.md) 私下通報，不要把可利用的細節或個人資料放進公開 Issue。

## English (UK)

This notice covers the features added by this fork. Upstream online lyrics and player integrations still follow the policies of those services; see [SECURITY.md](SECURITY.md).

- **Original Chinese track titles:** When Apple Music supplies an English title that meets the lookup criteria, Melos can send the current track title and artist to Apple's public iTunes catalogue. It can then look up the Chinese title using the public track ID.
- **Animated artwork:** When looking up artwork for the current track, Melos can send the artist, track or album title, and catalogue region to Apple's public catalogue. It can then fetch artwork from Apple's public album pages and media servers. Artwork files may be cached locally. These requests do not send Apple Music sign-in credentials.
- **Waveforms and pronunciation:** When synced lyrics are unavailable, supported Windows versions can sample the local Apple Music playback process and calculate a waveform in memory. The waveform feature does not record audio to disk or upload it. Japanese, Korean and Cantonese pronunciation guides can also be produced with local dictionaries. Online lyric lookups still require a network connection.

Report security issues privately as described in [SECURITY.md](SECURITY.md), not in a public issue with sensitive details or personal information.
