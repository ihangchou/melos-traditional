# Fork changes
## 2026-12-23 · 2.0.10-traditional.2

- 改善粵語錄音辨識、中文曲名查找與工作列／桌面卡片的一致性；工作列歌詞面板亦可顯示動態封面。
- 選擇性納入上游 V2.0.18 的音訊會話隔離、非阻塞記憶體回收、歌詞刷新計時及全屏封面編碼修正。保留本 fork 的介面、取色與動態封面設計。
- 依據 [Yourkaikai/Melos V2.0.18](https://github.com/Yourkaikai/Melos/tree/V2.0.18)（a9aa896）的 BUG-631、671、673、678、679、683、684（幀率計時部分）及相應測試。感謝原作者與上游貢獻者；授權及第三方致謝保留。

- Improved Cantonese recording recognition, original Chinese title lookup and consistency between taskbar and desktop cards. Animated artwork is available in the taskbar lyrics panel.
- Adapted selected upstream V2.0.18 fixes for audio-session routing, non-blocking memory reclamation, lyric frame pacing and full-screen artwork encoding. Retained this fork's layout, palette and animated artwork design.
- With thanks to the original Melos authors and contributors. Changes and regression tests were adapted from the upstream tag linked above, with ChatGPT assistance.

## 2026-12-20 · Windows packaging

Added the fork's installer recipe, optional Apple Music follower and notices for binary distribution. Fork builds use a local OpenCC compatibility adapter instead of distributing the legacy CHTCHSConv converter binary. The fork installer does not use upstream Melos automatic updates. No user settings or media caches are packaged.

## 2026-12-20 · Interface documentation

Documented design inspiration and the Windows fork's visual and motion changes in the bilingual README. Added Windows demonstration screenshots, contributor credits, and a privacy notice for the fork. No application code changed.

## 2026-12-19 · Windows community snapshot

Modified from Melos V2.0.10, upstream commit 9f1e23766080b7bd5b6a228661ab4d0373899dae. ChatGPT assisted with parts of the implementation, tests and documentation.

- Added Traditional Chinese lyric handling, recording-verified Chinese title lookup, Japanese/Korean romanisation and Cantonese Jyutping.
- Refined lyric navigation, typography, shared palettes, artwork transitions, on-demand animation, scrolling labels and native no-lyrics waveforms.
- Avoided redundant native waveform drawing and kept unused Janome bytecode out of Windows build outputs.
